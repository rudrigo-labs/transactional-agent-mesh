using Agent.Orchestrator.Worker.Services;
using BuildingBlocks.Contracts.Events;
using MassTransit;

namespace Agent.Orchestrator.Worker.Consumers;

public sealed class ChatMessageReceivedConsumer(
    AgentOrchestratorService orchestrator,
    ILogger<ChatMessageReceivedConsumer> logger) : IConsumer<ChatMessageReceivedEvent>
{
    public async Task Consume(ConsumeContext<ChatMessageReceivedEvent> context)
    {
        var msg = context.Message;

        logger.LogInformation(
            "Turno recebido | SessionId: {SessionId} | MessageId: {MessageId}",
            msg.SessionId,
            msg.MessageId);

        var result = await orchestrator.ProcessTurnAsync(
            msg.SessionId,
            msg.UserMessage,
            context.CancellationToken);

        logger.LogInformation(
            "Turno concluído em {Elapsed}ms | Tools: [{Tools}]",
            result.ElapsedMilliseconds,
            string.Join(", ", result.ToolsUsed));

        await context.Publish(new AgentReplyReadyEvent(
            msg.MessageId,
            msg.SessionId,
            result.ReplyText,
            result.ToolsUsed,
            result.ElapsedMilliseconds,
            DateTimeOffset.UtcNow), context.CancellationToken);
    }
}