using System.Collections.Concurrent;

namespace OrderManagement.Api.Services.AI;

public sealed class InMemoryConversationStore
{
    private readonly ConcurrentDictionary<Guid, ConversationState>
        _conversations = new();

    public ConversationState GetOrCreate(Guid conversationId)
    {
        return _conversations.GetOrAdd(
            conversationId,
            _ => new ConversationState());
    }
}