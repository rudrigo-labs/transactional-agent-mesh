namespace Scheduling.Domain.Service.Domain;

public sealed class ProcessedIdempotencyKey
{
    public string IdempotencyKey { get; set; } = string.Empty;
    public string ProtocolNumber { get; set; } = string.Empty;
    public string ResponsePayloadJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}