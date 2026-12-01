using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IDocumentChunker
{
    IReadOnlyList<DocumentChunk> Chunk(
        KnowledgeDocument document);
}