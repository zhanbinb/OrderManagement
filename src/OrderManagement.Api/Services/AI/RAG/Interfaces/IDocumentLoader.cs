using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IDocumentLoader
{
    Task<KnowledgeDocument> LoadAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}