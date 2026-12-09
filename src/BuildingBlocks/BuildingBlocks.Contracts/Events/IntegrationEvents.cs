namespace BuildingBlocks.Contracts.Events;

// Gateway -> Agent.Orchestrator.Worker
public sealed record ChatMessageReceivedEvent(
    Guid MessageId,
    string SessionId,
    string UserMessage,
    DateTimeOffset TimestampUtc);

// Agent.Orchestrator.Worker -> Gateway (para devolução via SignalR)
public sealed record AgentReplyReadyEvent(
    Guid CorrelationMessageId,
    string SessionId,
    string ReplyText,
    IReadOnlyList<string> ToolsUsed,
    long ElapsedMilliseconds,
    DateTimeOffset TimestampUtc);

// Scheduling.Domain.Service -> Notification.Worker
public sealed record VisitScheduledEvent(
    string ProtocolNumber,
    string CustomerName,
    string CustomerEmail,
    string EquipmentType,
    DateOnly ScheduledDate,
    string Period,
    decimal VisitFee,
    DateTimeOffset ScheduledAtUtc);