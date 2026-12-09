using Agent.Orchestrator.Worker.Memory;
using Microsoft.Extensions.AI;

namespace Agent.Evals.Fakes;

public sealed class InMemorySessionMemoryStore : ISessionMemoryStore
{
    private readonly Dictionary<string, List<ChatMessage>> _store = [];

    public Task<List<ChatMessage>> GetHistoryAsync(string sessionId, CancellationToken ct = default)
    {
        if (_store.TryGetValue(sessionId, out var messages))
            return Task.FromResult(messages.ToList());

        return Task.FromResult<List<ChatMessage>>([]);
    }

    public Task SaveHistoryAsync(
        string sessionId,
        IReadOnlyList<ChatMessage> messages,
        CancellationToken ct = default)
    {
        _store[sessionId] = messages.ToList();
        return Task.CompletedTask;
    }
}