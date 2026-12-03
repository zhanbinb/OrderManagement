using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using OrderManagement.Api.Services.AI.Models;

namespace OrderManagement.Api.Services.AI.Store;

public sealed class RedisAgentActionStore(
    IDistributedCache cache) : IAgentActionStore
{
    private static string GetKey(string operationId)
        => $"agent:pending-action:{operationId}";

    private static string GetSessionKey(string userId, string sessionId)
        => $"agent:pending-session:{userId}:{sessionId}";

    private static readonly DistributedCacheEntryOptions CacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
    };

    public async Task SaveAsync(
        PendingAgentAction action,
        CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(action);

        // 按操作 ID 保存
        await cache.SetStringAsync(
            GetKey(action.OperationId),
            json,
            CacheOptions,
            cancellationToken);

        // 按用户 + SessionId 建立索引
        await cache.SetStringAsync(
            GetSessionKey(action.UserId, action.SessionId),
            action.OperationId,
            CacheOptions,
            cancellationToken);
    }

    public async Task<PendingAgentAction?> GetAsync(
        string operationId,
        CancellationToken cancellationToken = default)
    {
        var json = await cache.GetStringAsync(
            GetKey(operationId),
            cancellationToken);

        return json == null
            ? null
            : JsonSerializer.Deserialize<PendingAgentAction>(json);
    }

    public async Task<PendingAgentAction?> GetPendingAsync(
        string userId,
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        var operationId = await cache.GetStringAsync(
            GetSessionKey(userId, sessionId),
            cancellationToken);

        if (string.IsNullOrWhiteSpace(operationId))
            return null;

        return await GetAsync(operationId, cancellationToken);
    }

    public async Task RemoveAsync(
        string operationId,
        CancellationToken cancellationToken = default)
    {
        // 先读取操作，取得用户和会话信息
        var action = await GetAsync(operationId, cancellationToken);

        await cache.RemoveAsync(
            GetKey(operationId),
            cancellationToken);

        if (action != null)
        {
            await cache.RemoveAsync(
                GetSessionKey(action.UserId, action.SessionId),
                cancellationToken);
        }
    }
}