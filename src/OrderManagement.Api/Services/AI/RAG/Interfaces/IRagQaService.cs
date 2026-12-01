using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IRagQaService
{
    Task<RagQaResponse> AskAsync(
        string question,
        int topK = 5,
        CancellationToken cancellationToken = default);
}