using System.Text.Json;
using BuildingBlocks.Contracts.Dtos;
using BuildingBlocks.Contracts.Events;
using BuildingBlocks.Messaging;
using BuildingBlocks.Observability;
using MassTransit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scheduling.Domain.Service.Data;
using Scheduling.Domain.Service.Domain;

var builder = WebApplication.CreateBuilder(args);

builder.AddMeshObservability("scheduling-domain-service");

builder.Services.AddDbContext<SchedulingDbContext>(opt =>
    opt.UseSqlite(builder.Configuration.GetConnectionString("SchedulingDb")));

builder.Services.AddMeshMessaging(builder.Configuration);
builder.Services.AddOpenApi();

var app = builder.Build();

await DbInitializer.SeedAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var group = app.MapGroup("/api/internal");

// 1. Consulta de cliente e status de garantia
group.MapGet("/customers/{cpf}/warranty", async (
    string cpf,
    SchedulingDbContext db,
    CancellationToken ct) =>
{
    var cleanCpf = new string(cpf.Where(char.IsDigit).ToArray());
    var customer = await db.CustomerEquipments
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.Cpf == cleanCpf, ct);

    if (customer is null)
        return Results.NotFound(new { message = "Cliente não encontrado para o CPF informado." });

    var today = DateOnly.FromDateTime(DateTime.UtcNow);

    return Results.Ok(new WarrantyStatusResponse(
        customer.Cpf,
        customer.CustomerName,
        customer.CustomerEmail,
        customer.EquipmentType,
        customer.SerialNumber,
        customer.IsUnderWarranty(today),
        customer.WarrantyExpiresAt));
});

// 2. Cálculo determinístico de taxa de visita e agenda disponível
group.MapGet("/visits/calculate-fee", (
    [FromQuery] string cep,
    [FromQuery] string equipmentType) =>
{
    var cleanCep = new string(cep.Where(char.IsDigit).ToArray());
    if (cleanCep.Length != 8)
        return Results.BadRequest(new { message = "CEP inválido. Informe 8 dígitos." });

    var baseFee = equipmentType.ToLowerInvariant() switch
    {
        "arcondicionado" => 150.00m,
        "geladeira" => 120.00m,
        "lavadora" => 110.00m,
        _ => 100.00m
    };

    // Acréscimo regional simples baseado no primeiro dígito do CEP
    var regionalSurcharge = cleanCep.StartsWith('3') ? 0m : 25.00m;
    var totalFee = baseFee + regionalSurcharge;

    var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
    var slots = new List<AvailableSlotDto>
    {
        new(tomorrow, "MANHA"),
        new(tomorrow, "TARDE"),
        new(tomorrow.AddDays(1), "MANHA")
    };

    return Results.Ok(new VisitFeeResponse(cleanCep, equipmentType, totalFee, slots));
});

// 3. Agendamento transacional com Idempotência + Publicação de Evento
group.MapPost("/visits/schedule", async (
    [FromHeader(Name = "X-Idempotency-Key")] string? idempotencyKey,
    [FromBody] ScheduleVisitRequest request,
    SchedulingDbContext db,
    IPublishEndpoint publishEndpoint,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(idempotencyKey))
        return Results.BadRequest(new { message = "Header X-Idempotency-Key é obrigatório." });

    // Verifica se essa chave já foi processada anteriormente
    var existing = await db.ProcessedIdempotencyKeys
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);

    if (existing is not null)
    {
        var cached = JsonSerializer.Deserialize<ScheduleVisitResponse>(existing.ResponsePayloadJson)!;
        return Results.Ok(cached with { WasIdempotentReplay = true });
    }

    var cleanCpf = new string(request.Cpf.Where(char.IsDigit).ToArray());
    var customer = await db.CustomerEquipments
        .FirstOrDefaultAsync(x => x.Cpf == cleanCpf, ct);

    if (customer is null)
        return Results.NotFound(new { message = "Cliente não encontrado." });

    var normalizedPeriod = request.Period.Trim().ToUpperInvariant();
    if (normalizedPeriod is not ("MANHA" or "TARDE"))
        return Results.BadRequest(new { message = "Período inválido. Utilize MANHA ou TARDE." });

    var today = DateOnly.FromDateTime(DateTime.UtcNow);
    var chargedFee = customer.IsUnderWarranty(today)
        ? 0.00m
        : customer.EquipmentType.ToLowerInvariant() switch
        {
            "arcondicionado" => 150.00m,
            "geladeira" => 120.00m,
            "lavadora" => 110.00m,
            _ => 100.00m
        };

    var protocol = $"OS-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

    var visit = new ServiceVisit
    {
        Id = Guid.NewGuid(),
        ProtocolNumber = protocol,
        Cpf = customer.Cpf,
        CustomerName = customer.CustomerName,
        EquipmentType = customer.EquipmentType,
        ScheduledDate = request.ScheduledDate,
        Period = normalizedPeriod,
        ChargedFee = chargedFee,
        CreatedAtUtc = DateTimeOffset.UtcNow
    };

    var response = new ScheduleVisitResponse(
        protocol,
        visit.Status,
        visit.ScheduledDate,
        visit.Period,
        visit.ChargedFee,
        WasIdempotentReplay: false);

    db.ServiceVisits.Add(visit);
    db.ProcessedIdempotencyKeys.Add(new ProcessedIdempotencyKey
    {
        IdempotencyKey = idempotencyKey,
        ProtocolNumber = protocol,
        ResponsePayloadJson = JsonSerializer.Serialize(response),
        CreatedAtUtc = DateTimeOffset.UtcNow
    });

    await db.SaveChangesAsync(ct);

    // Dispara evento de domínio para o Notification.Worker
    await publishEndpoint.Publish(new VisitScheduledEvent(
        protocol,
        customer.CustomerName,
        customer.CustomerEmail,
        customer.EquipmentType,
        visit.ScheduledDate,
        visit.Period,
        visit.ChargedFee,
        visit.CreatedAtUtc), ct);

    return Results.Created($"/api/internal/visits/{protocol}", response);
});

app.Run();