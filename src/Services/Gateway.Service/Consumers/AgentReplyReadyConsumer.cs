using BuildingBlocks.Contracts.Events;
using Gateway.Service.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;

namespace Gateway.Service.Consumers;

public sealed class AgentReplyReadyConsumer(
    IHubContext<ChatHub> hubContext,
    IConnectionMultiplexer redis,
    ILogger<AgentReplyReadyConsumer> logger) : IConsumer<AgentReplyReadyEvent>
{
    public async Task Consume(ConsumeContext<AgentReplyReadyEvent> context)
    {
        var evt = context.Message;

        // Libera o lock de concorrência da sessão no Redis
        var db = redis.GetDatabase();
        await db.KeyDeleteAsync($"mesh:lock:session:{evt.SessionId}");

        logger.LogInformation(
            "Entregando resposta via SignalR | SessionId: {SessionId} | Tools: [{Tools}]",
            evt.SessionId,
            string.Join(", ", evt.ToolsUsed));

        await hubContext.Clients.Group(evt.SessionId).SendAsync(
            "ReceiveAgentReply",
            new
            {
                evt.CorrelationMessageId,
                evt.SessionId,
                evt.ReplyText,
                evt.ToolsUsed,
                evt.ElapsedMilliseconds,
                evt.TimestampUtc
            },
            context.CancellationToken);
    }
}