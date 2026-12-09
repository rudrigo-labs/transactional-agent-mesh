using BuildingBlocks.Contracts.Events;
using BuildingBlocks.Messaging;
using BuildingBlocks.Observability;
using Gateway.Service.Consumers;
using Gateway.Service.Hubs;
using MassTransit;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.AddMeshObservability("gateway-service");

var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));

builder.Services.AddSignalR();

builder.Services.AddMeshMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<AgentReplyReadyConsumer>();
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<ChatHub>("/hubs/chat");

app.MapPost("/api/chat/{sessionId}", async (
    string sessionId,
    ChatMessageRequest request,
    IConnectionMultiplexer redis,
    IPublishEndpoint publishEndpoint,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Message))
        return Results.BadRequest(new { message = "A mensagem não pode ser vazia." });

    // Lock distribuído (SET NX com TTL de segurança de 30s) para evitar turnos concorrentes na mesma sessão
    var db = redis.GetDatabase();
    var lockKey = $"mesh:lock:session:{sessionId}";
    var acquired = await db.StringSetAsync(lockKey, "processing", TimeSpan.FromSeconds(30), When.NotExists);

    if (!acquired)
        return Results.Conflict(new { message = "Já existe uma mensagem em processamento para esta sessão. Aguarde a resposta." });

    var messageId = Guid.NewGuid();

    await publishEndpoint.Publish(new ChatMessageReceivedEvent(
        messageId,
        sessionId,
        request.Message.Trim(),
        DateTimeOffset.UtcNow), ct);

    return Results.Accepted($"/api/chat/{sessionId}/{messageId}", new { messageId, sessionId, status = "QUEUED" });
});

app.Run();

public sealed record ChatMessageRequest(string Message);