using System.Text.Json;
using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Models;
using StackExchange.Redis;

namespace OrderManagement.Api.Services.AI.RAG;

public sealed class RedisRagConversationStore(
    IConnectionMultiplexer redis) : IRagConversationStore
{
    private const int MaxMessages = 20;

    private readonly IDatabase _db = redis.GetDatabase();

    private static string GetKey(string conversationId)
        => $"rag:conversation:{conversationId}";

    public async Task<IReadOnlyList<RagConversationMessage>> GetHistoryAsync(
        string conversationId,
        CancellationToken cancellationToken = default)
    {
        var values = await _db.ListRangeAsync(GetKey(conversationId));

        return values
            .Where(x => !x.IsNullOrEmpty)
            .Select(x => JsonSerializer.Deserialize<RagConversationMessage>(
                x.ToString()))
            .Where(x => x != null)
            .Cast<RagConversationMessage>()
            .ToList();
    }

    public async Task AddMessageAsync(
        string conversationId,
        string role,
        string content,
        CancellationToken cancellationToken = default)
    {
        var message = new RagConversationMessage(
            role,
            content,
            DateTime.UtcNow);

        var json = JsonSerializer.Serialize(message);
        var key = GetKey(conversationId);

        await _db.ListRightPushAsync(key, json);

        // 只保留最近 20 条消息
        await _db.ListTrimAsync(key, -MaxMessages, -1);

        // 30 天过期
        await _db.KeyExpireAsync(key, TimeSpan.FromDays(30));
    }
}