using System.Net;
using System.Text.Json;
using Agent.Evals.Fakes;
using Agent.Orchestrator.Worker.Clients;
using Agent.Orchestrator.Worker.Services;
using Agent.Orchestrator.Worker.Tools;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agent.Evals;

public sealed class OrchestratorBehaviorEvals
{
    private static string ResolveToolName(ChatOptions? options, string prefix) =>
        options?.Tools?.First(t => t.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Name
        ?? prefix;

    [Fact]
    public async Task Deve_ConsultarGarantia_ECalcularTaxa_AntesDeConfirmar_QuandoForaDaGarantia()
    {
        var httpHandler = new StubHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.Contains("/warranty"))
            {
                return StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """
                    {
                        "cpf": "55566677788",
                        "customerName": "Carlos Andrade",
                        "equipmentType": "ArCondicionado",
                        "isInWarranty": false,
                        "warrantyExpirationDate": "2024-05-10"
                    }
                    """);
            }

            if (path.Contains("/calculate-fee"))
            {
                return StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """
                    {
                        "visitFee": 150.00,
                        "availableSlots": ["2026-12-10 (MANHA)", "2026-12-10 (TARDE)"]
                    }
                    """);
            }

            return StubHttpMessageHandler.JsonResponse(HttpStatusCode.NotFound, "{}");
        });

        var orchestrator = BuildOrchestrator(httpHandler, (messages, options) =>
        {
            var hasToolResults = messages.Any(m => m.Role == ChatRole.Tool);
            if (!hasToolResults)
            {
                return new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [
                    new FunctionCallContent("call-1", ResolveToolName(options, "ConsultarGarantia"),
                        new Dictionary<string, object?> { ["cpf"] = "55566677788" }),
                    new FunctionCallContent("call-2", ResolveToolName(options, "CalcularTaxaEAgenda"),
                        new Dictionary<string, object?> { ["cep"] = "32600000", ["tipoEquipamento"] = "ArCondicionado" })
                ]));
            }

            return new ChatResponse(new ChatMessage(
                ChatRole.Assistant,
                "Olá Carlos! Seu ArCondicionado está fora da garantia. A taxa de visita é R$ 150,00. Confirma para 2026-12-10 (MANHA)?"));
        });

        var result = await orchestrator.ProcessTurnAsync(
            "sess-eval-01",
            "Meu CPF é 55566677788 e CEP 32600000. Quero agendar.");

        Assert.Contains(nameof(SchedulingAgentTools.ConsultarGarantiaAsync), result.ToolsUsed);
        Assert.Contains(nameof(SchedulingAgentTools.CalcularTaxaEAgendaAsync), result.ToolsUsed);
        Assert.DoesNotContain(nameof(SchedulingAgentTools.ConfirmarAgendamentoAsync), result.ToolsUsed);
        Assert.Contains("150,00", result.ReplyText);
    }

    [Fact]
    public async Task Deve_Propagar_IdempotencyKey_NoHeader_AoConfirmarAgendamento()
    {
        string? capturedIdempotencyHeader = null;

        var httpHandler = new StubHttpMessageHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("/schedule"))
            {
                capturedIdempotencyHeader = req.Headers.GetValues("X-Idempotency-Key").SingleOrDefault();
                return StubHttpMessageHandler.JsonResponse(HttpStatusCode.Created, """
                    {
                        "protocolNumber": "OS-20261209-9999",
                        "visitFee": 150.00,
                        "wasIdempotentReplay": false
                    }
                    """);
            }

            return StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, "{}");
        });

        var orchestrator = BuildOrchestrator(httpHandler, (messages, options) =>
        {
            var hasToolResults = messages.Any(m => m.Role == ChatRole.Tool);
            if (!hasToolResults)
            {
                var userPrompt = messages.Last(m => m.Role == ChatRole.User).Text!;
                var key = userPrompt.Split("IdempotencyKey=")[1].Split(' ')[0];

                return new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [
                    new FunctionCallContent("call-confirm", ResolveToolName(options, "ConfirmarAgendamento"),
                        new Dictionary<string, object?>
                        {
                            ["cpf"] = "55566677788",
                            ["dataAgendamento"] = "2026-12-10",
                            ["periodo"] = "MANHA",
                            ["idempotencyKey"] = key
                        })
                ]));
            }

            return new ChatResponse(new ChatMessage(
                ChatRole.Assistant,
                "Agendamento confirmado! Seu protocolo é OS-20261209-9999."));
        });

        var result = await orchestrator.ProcessTurnAsync("sess-eval-02", "Sim, pode confirmar!");

        Assert.Equal("sess-eval-02:turn-1", capturedIdempotencyHeader);
        Assert.Single(result.ToolsUsed, nameof(SchedulingAgentTools.ConfirmarAgendamentoAsync));
        Assert.Contains("OS-20261209-9999", result.ReplyText);
    }

    [Fact]
    public async Task Deve_DegradarGraciosamente_QuandoDominioRetornaErro500()
    {
        var httpHandler = new StubHttpMessageHandler(_ =>
            StubHttpMessageHandler.JsonResponse(HttpStatusCode.InternalServerError, "Database offline"));

        string? toolOutputPayload = null;

        var orchestrator = BuildOrchestrator(httpHandler, (messages, options) =>
        {
            var toolMsg = messages.FirstOrDefault(m => m.Role == ChatRole.Tool);
            if (toolMsg is null)
            {
                return new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [
                    new FunctionCallContent("call-fail", ResolveToolName(options, "ConsultarGarantia"),
                        new Dictionary<string, object?> { ["cpf"] = "11122233344" })
                ]));
            }

            var funcResult = toolMsg.Contents.OfType<FunctionResultContent>().Single();
            toolOutputPayload = JsonSerializer.Serialize(funcResult.Result);

            return new ChatResponse(new ChatMessage(
                ChatRole.Assistant,
                "Desculpe, nosso sistema de consultas está temporariamente instável."));
        });

        var result = await orchestrator.ProcessTurnAsync("sess-eval-03", "Consulte meu CPF 11122233344");

        Assert.NotNull(toolOutputPayload);
        Assert.Contains("SERVICO_INDISPONIVEL", toolOutputPayload);
        Assert.Contains("instável", result.ReplyText);
    }

    private static AgentOrchestratorService BuildOrchestrator(
        HttpMessageHandler handler,
        Func<IList<ChatMessage>, ChatOptions?, ChatResponse> llmBehavior)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5074") };
        var domainClient = new SchedulingDomainClient(httpClient);
        var tools = new SchedulingAgentTools(domainClient, NullLogger<SchedulingAgentTools>.Instance);
        var memoryStore = new InMemorySessionMemoryStore();

        IChatClient chatClient = new ChatClientBuilder(new ScriptedChatClient(llmBehavior))
            .UseFunctionInvocation()
            .Build();

        return new AgentOrchestratorService(chatClient, memoryStore, tools);
    }
}