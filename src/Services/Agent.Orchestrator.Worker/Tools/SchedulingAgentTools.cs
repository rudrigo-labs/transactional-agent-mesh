using System.ComponentModel;
using System.Text.Json;
using Agent.Orchestrator.Worker.Clients;
using BuildingBlocks.Contracts.Dtos;

namespace Agent.Orchestrator.Worker.Tools;

public sealed class SchedulingAgentTools(
    SchedulingDomainClient domainClient,
    ILogger<SchedulingAgentTools> logger)
{
    private readonly List<string> _invokedTools = [];
    public IReadOnlyList<string> InvokedTools => _invokedTools;

    [Description("Consulta os dados do cliente, o equipamento cadastrado e se ele ainda está dentro do prazo de garantia a partir do CPF.")]
    public async Task<string> ConsultarGarantiaAsync(
        [Description("CPF do cliente contendo apenas os 11 dígitos numéricos")] string cpf)
    {
        _invokedTools.Add(nameof(ConsultarGarantiaAsync));
        try
        {
            var result = await domainClient.GetWarrantyStatusAsync(cpf);
            if (result is null)
                return JsonSerializer.Serialize(new { encontrado = false, mensagem = "Nenhum cliente cadastrado com este CPF." });

            return JsonSerializer.Serialize(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao consultar garantia no Scheduling.Domain.Service");
            return JsonSerializer.Serialize(new { erro = "SERVICO_INDISPONIVEL", mensagem = "O sistema de garantias está temporariamente indisponível." });
        }
    }

    [Description("Calcula o valor exato da taxa de visita técnica e retorna os horários disponíveis quando o equipamento está fora da garantia (ou para consulta de agenda).")]
    public async Task<string> CalcularTaxaEAgendaAsync(
        [Description("CEP do endereço do cliente com 8 dígitos numéricos")] string cep,
        [Description("Tipo do equipamento: Geladeira, Lavadora ou ArCondicionado")] string tipoEquipamento)
    {
        _invokedTools.Add(nameof(CalcularTaxaEAgendaAsync));
        try
        {
            var result = await domainClient.CalculateVisitFeeAsync(cep, tipoEquipamento);
            return JsonSerializer.Serialize(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao calcular taxa e agenda no Scheduling.Domain.Service");
            return JsonSerializer.Serialize(new { erro = "SERVICO_INDISPONIVEL", mensagem = "Não foi possível consultar valores e agenda no momento." });
        }
    }

    [Description("Confirma e grava definitivamente o agendamento da visita técnica. ATENÇÃO: Só chame esta ferramenta após o cliente confirmar explicitamente a data, o período e o valor da taxa (quando fora da garantia).")]
    public async Task<string> ConfirmarAgendamentoAsync(
        [Description("CPF do cliente (11 dígitos)")] string cpf,
        [Description("Data escolhida no formato YYYY-MM-DD")] string dataAgendamento,
        [Description("Período escolhido: MANHA ou TARDE")] string periodo,
        [Description("Chave de idempotência exata fornecida no contexto da mensagem atual")] string idempotencyKey)
    {
        _invokedTools.Add(nameof(ConfirmarAgendamentoAsync));
        try
        {
            if (!DateOnly.TryParse(dataAgendamento, out var parsedDate))
                return JsonSerializer.Serialize(new { erro = "DATA_INVALIDA", mensagem = "Formato de data inválido. Use YYYY-MM-DD." });

            var response = await domainClient.ScheduleVisitAsync(
                new ScheduleVisitRequest(cpf, parsedDate, periodo),
                idempotencyKey);

            return JsonSerializer.Serialize(response);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao confirmar agendamento no Scheduling.Domain.Service");
            return JsonSerializer.Serialize(new { erro = "SERVICO_INDISPONIVEL", mensagem = "Não foi possível concluir o agendamento agora." });
        }
    }
}