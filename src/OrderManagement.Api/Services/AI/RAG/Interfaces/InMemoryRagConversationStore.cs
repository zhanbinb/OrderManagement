using System.Collections.Concurrent;
using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public sealed class InMemoryRagConversationStore : IRagConversationStore
{
    private const int MaxMessages = 20;

    private readonly ConcurrentDictionary<
        string,
        List<RagConversationMessage>> _conversations = new();

    public Task<IReadOnlyList<RagConversationMessage>> GetHistoryAsync(
        string conversationId,
        CancellationToken cancellationToken = default)
    {
        if (!_conversations.TryGetValue(conversationId, out var messages))
        {
            return Task.FromResult<IReadOnlyList<RagConversationMessage>>(
                Array.Empty<RagConversationMessage>());
        }

        lock (messages)
        {
            return Task.FromResult<IReadOnlyList<RagConversationMessage>>(
                messages.ToList());
        }
    }

    public Task AddMessageAsync(
        string conversationId,
        string role,
        string content,
        CancellationToken cancellationToken = default)
    {
        var messages = _conversations.GetOrAdd(
            conversationId,
            _ => new List<RagConversationMessage>());

        lock (messages)
        {
            messages.Add(new RagConversationMessage(
                role,
                content,
                DateTime.UtcNow));

            // 最多保留最近 20 条消息，即 10 轮问答
            if (messages.Count > MaxMessages)
            {
                messages.RemoveRange(
                    0,
                    messages.Count - MaxMessages);
            }
        }

        return Task.CompletedTask;
    }
}