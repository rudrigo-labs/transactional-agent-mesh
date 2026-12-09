using System.Net;
using System.Net.Http.Json;
using BuildingBlocks.Contracts.Dtos;

namespace Agent.Orchestrator.Worker.Clients;

public sealed class SchedulingDomainClient(HttpClient httpClient)
{
    public async Task<WarrantyStatusResponse?> GetWarrantyStatusAsync(string cpf, CancellationToken ct = default)
    {
        var response = await httpClient.GetAsync($"/api/internal/customers/{cpf}/warranty", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<WarrantyStatusResponse>(ct);
    }

    public async Task<VisitFeeResponse> CalculateVisitFeeAsync(
        string cep,
        string equipmentType,
        CancellationToken ct = default)
    {
        var url = $"/api/internal/visits/calculate-fee?cep={Uri.EscapeDataString(cep)}&equipmentType={Uri.EscapeDataString(equipmentType)}";
        var response = await httpClient.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<VisitFeeResponse>(ct))!;
    }

    public async Task<ScheduleVisitResponse> ScheduleVisitAsync(
        ScheduleVisitRequest request,
        string idempotencyKey,
        CancellationToken ct = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/internal/visits/schedule")
        {
            Content = JsonContent.Create(request)
        };
        message.Headers.Add("X-Idempotency-Key", idempotencyKey);

        var response = await httpClient.SendAsync(message, ct);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ScheduleVisitResponse>(ct))!;
    }
}