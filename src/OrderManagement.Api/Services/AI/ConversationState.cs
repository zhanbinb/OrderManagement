using Microsoft.Extensions.AI;

namespace OrderManagement.Api.Services.AI;

public sealed class ConversationState
{
    public List<ChatMessage> Messages { get; } = [];

    public SemaphoreSlim Lock { get; } = new(1, 1);
}