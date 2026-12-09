using System.Diagnostics;
using Agent.Orchestrator.Worker.Memory;
using Agent.Orchestrator.Worker.Tools;
using BuildingBlocks.Observability;
using Microsoft.Extensions.AI;

namespace Agent.Orchestrator.Worker.Services;

public sealed record OrchestrationResult(
    string ReplyText,
    IReadOnlyList<string> ToolsUsed,
    long ElapsedMilliseconds);

public sealed class AgentOrchestratorService(
    IChatClient chatClient,
    ISessionMemoryStore memoryStore,
    SchedulingAgentTools tools)
{
    private static readonly ActivitySource ActivitySource = new(ObservabilityExtensions.ActivitySourceName);

    private const string SystemPrompt = """
        Você é um agente operacional de atendimento técnico da Assistência Técnica Mesh.
        Responda sempre em português do Brasil, de forma objetiva, educada e precisa.

        REGRAS INVIOLÁVEIS DE OPERAÇÃO:
        1. NUNCA invente valores de taxa, datas disponíveis, protocolos ou status de garantia. Consulte sempre as ferramentas.
        2. Sempre peça o CPF do cliente antes de verificar garantia ou agendar.
        3. Se o equipamento estiver FORA DA GARANTIA, você DEVE chamar CalcularTaxaEAgendaAsync (pedindo o CEP se ainda não tiver), informar o valor exato da taxa ao cliente e aguardar a confirmação explícita ("sim", "pode confirmar", etc.) antes de chamar ConfirmarAgendamentoAsync.
        4. Se o equipamento estiver DENTRO DA GARANTIA, a visita é gratuita, mas ainda assim consulte CalcularTaxaEAgendaAsync para obter as datas disponíveis e confirme data/período com o cliente antes de chamar ConfirmarAgendamentoAsync.
        5. Ao chamar ConfirmarAgendamentoAsync, passe exatamente a IdempotencyKey informada no contexto do turno atual.
        6. Se alguma ferramenta retornar SERVICO_INDISPONIVEL, peça desculpas e informe que o sistema está instável no momento, sem inventar dados.
        """;

    public async Task<OrchestrationResult> ProcessTurnAsync(
        string sessionId,
        string userMessage,
        CancellationToken ct = default)
    {
        using var activity = ActivitySource.StartActivity("Agent.ProcessTurn");
        activity?.SetTag("session.id", sessionId);

        var sw = Stopwatch.StartNew();
        var history = await memoryStore.GetHistoryAsync(sessionId, ct);

        // Remove eventual mensagem System antiga se existir no Redis
        history.RemoveAll(m => m.Role == ChatRole.System);

        var turnNumber = history.Count(m => m.Role == ChatRole.User) + 1;
        var idempotencyKey = $"{sessionId}:turn-{turnNumber}";

        history.Add(new ChatMessage(
            ChatRole.User,
            $"[Contexto Interno: IdempotencyKey={idempotencyKey} | DataAtual={DateTime.UtcNow:yyyy-MM-dd}]\n{userMessage}"));

        var options = new ChatOptions
        {
            Instructions = SystemPrompt,
            Temperature = 0.1f,
            Tools =
             [
                AIFunctionFactory.Create(tools.ConsultarGarantiaAsync, name: "ConsultarGarantia"),
                AIFunctionFactory.Create(tools.CalcularTaxaEAgendaAsync, name: "CalcularTaxaEAgenda"),
                AIFunctionFactory.Create(tools.ConfirmarAgendamentoAsync, name: "ConfirmarAgendamento")
             ]
        };

        ChatResponse response;
        try
        {
            response = await chatClient.GetResponseAsync(history, options, ct);
        }
        catch (System.ClientModel.ClientResultException ex)
        {
            var rawBody = ex.GetRawResponse()?.Content.ToString();
            Console.WriteLine($"[GEMINI HTTP {ex.Status}] {rawBody}");
            throw;
        }

        var replyText = string.IsNullOrWhiteSpace(response.Text)
            ? "Não consegui processar sua solicitação no momento. Poderia reformular?"
            : response.Text;

        history.Add(new ChatMessage(ChatRole.Assistant, replyText));
        await memoryStore.SaveHistoryAsync(sessionId, TrimHistory(history, maxMessages: 14), ct);

        sw.Stop();
        activity?.SetTag("agent.tools_used", string.Join(",", tools.InvokedTools));
        activity?.SetTag("agent.elapsed_ms", sw.ElapsedMilliseconds);

        return new OrchestrationResult(replyText, tools.InvokedTools.ToList(), sw.ElapsedMilliseconds);
    }

    private static List<ChatMessage> TrimHistory(List<ChatMessage> history, int maxMessages)
    {
        if (history.Count <= maxMessages)
            return history;

        return history.Skip(history.Count - maxMessages).ToList();
    }
}