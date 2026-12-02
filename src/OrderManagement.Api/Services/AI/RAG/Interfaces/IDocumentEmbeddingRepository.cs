using OrderManagement.Api.Services.AI.RAG.Models;
using Pgvector;

namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IDocumentEmbeddingRepository
{
    /// <summary>
    /// 保存文档 Chunk 向量
    /// </summary>
    Task SaveAsync(
        DocumentChunkEmbedding embedding,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 批量保存文档 Chunk 向量
    /// </summary>
    Task SaveBatchAsync(
        IReadOnlyList<DocumentChunkEmbedding> embeddings,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 根据查询向量检索最相似的文档
    /// </summary>
    Task<IReadOnlyList<RagRetrievedChunk>> SearchSimilarAsync(
        Vector queryVector,
        int topK = 5,
        CancellationToken cancellationToken = default);
    
    Task<IReadOnlyList<RagRetrievedChunk>> HybridSearchAsync(
        Vector queryVector,
        string keywordQuery,
        int topK = 5,
        CancellationToken cancellationToken = default);
}