using Microsoft.Extensions.AI;

namespace Agent.Orchestrator.Worker.Memory;

public interface ISessionMemoryStore
{
    Task<List<ChatMessage>> GetHistoryAsync(string sessionId, CancellationToken ct = default);
    Task SaveHistoryAsync(string sessionId, IReadOnlyList<ChatMessage> messages, CancellationToken ct = default);
}