using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IRagRetrievalService
{
    Task<IReadOnlyList<RagRetrievedChunk>> RetrieveAsync(
        string question,
        int topK = 5,
        CancellationToken cancellationToken = default);
}