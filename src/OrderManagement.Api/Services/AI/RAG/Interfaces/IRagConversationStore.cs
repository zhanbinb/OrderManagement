using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IRagConversationStore
{
    Task<IReadOnlyList<RagConversationMessage>> GetHistoryAsync(
        string conversationId,
        CancellationToken cancellationToken = default);

    Task AddMessageAsync(
        string conversationId,
        string role,
        string content,
        CancellationToken cancellationToken = default);
}