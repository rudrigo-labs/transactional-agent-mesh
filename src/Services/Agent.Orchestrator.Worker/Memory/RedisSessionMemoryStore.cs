using System.Text.Json;
using Microsoft.Extensions.AI;
using StackExchange.Redis;

namespace Agent.Orchestrator.Worker.Memory;

public sealed class RedisSessionMemoryStore(IConnectionMultiplexer redis) : ISessionMemoryStore
{
    private static readonly TimeSpan SessionTtl = TimeSpan.FromMinutes(30);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record StoredMessage(string Role, string Text);

    public async Task<List<ChatMessage>> GetHistoryAsync(string sessionId, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        var raw = await db.StringGetAsync(GetKey(sessionId));

        if (raw.IsNullOrEmpty)
            return [];

        var stored = JsonSerializer.Deserialize<List<StoredMessage>>((string)raw!, JsonOptions) ?? [];
        return stored.Select(m => new ChatMessage(new ChatRole(m.Role), m.Text)).ToList();
    }

    public async Task SaveHistoryAsync(
        string sessionId,
        IReadOnlyList<ChatMessage> messages,
        CancellationToken ct = default)
    {
        var db = redis.GetDatabase();

        // Persiste apenas mensagens com conteúdo textual (System, User, Assistant)
        var serializable = messages
            .Where(m => !string.IsNullOrWhiteSpace(m.Text))
            .Select(m => new StoredMessage(m.Role.Value, m.Text))
            .ToList();

        var json = JsonSerializer.Serialize(serializable, JsonOptions);
        await db.StringSetAsync(GetKey(sessionId), json, SessionTtl);
    }

    private static string GetKey(string sessionId) => $"mesh:session:{sessionId}:history";
}