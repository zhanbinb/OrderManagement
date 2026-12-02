using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IRerankService
{
    Task<IReadOnlyList<RagRetrievedChunk>> RerankAsync(
        string question,
        IReadOnlyList<RagRetrievedChunk> documents,
        int? topN = null,
        CancellationToken cancellationToken = default);
}