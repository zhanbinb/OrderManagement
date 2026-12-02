using Microsoft.EntityFrameworkCore;
using OrderManagement.Api.Data;
using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Models;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace OrderManagement.Api.Services.AI.RAG.Repositories;

public sealed class DocumentEmbeddingRepository(
    ApplicationDbContext dbContext)
    : IDocumentEmbeddingRepository
{
    public async Task SaveAsync(
        DocumentChunkEmbedding embedding,
        CancellationToken cancellationToken = default)
    {
        await dbContext.DocumentChunkEmbeddings.AddAsync(
            embedding,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveBatchAsync(
        IReadOnlyList<DocumentChunkEmbedding> embeddings,
        CancellationToken cancellationToken = default)
    {
        if (embeddings.Count == 0)
            return;

        await dbContext.DocumentChunkEmbeddings.AddRangeAsync(
            embeddings,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RagRetrievedChunk>> SearchSimilarAsync(
        Vector queryVector,
        int topK = 5,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.DocumentChunkEmbeddings
            .AsNoTracking()
            .OrderBy(x => x.Embedding.CosineDistance(queryVector))
            .Take(topK)
            .Select(x => new RagRetrievedChunk(
                x.DocumentChunkId,
                x.SourceFileName,
                x.Content,
                x.Embedding.CosineDistance(queryVector)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RagRetrievedChunk>> HybridSearchAsync(
        Vector queryVector,
        string keywordQuery,
        int topK = 5,
        CancellationToken cancellationToken = default)
    {
        const int candidateCount = 20;
        const int rrfK = 60;

        // 1. 向量检索
        var vectorResults = await dbContext.DocumentChunkEmbeddings
            .AsNoTracking()
            .OrderBy(x => x.Embedding.CosineDistance(queryVector))
            .Take(candidateCount)
            .Select(x => new RagRetrievedChunk(
                x.DocumentChunkId,
                x.SourceFileName,
                x.Content,
                x.Embedding.CosineDistance(queryVector)))
            .ToListAsync(cancellationToken);

        // 2. 全文检索
        var keywordResults = await dbContext.DocumentChunkEmbeddings
            .FromSqlInterpolated($"""
                                  SELECT *
                                  FROM document_chunk_embeddings
                                  WHERE search_vector @@ plainto_tsquery('simple', {keywordQuery})
                                  ORDER BY ts_rank_cd(
                                      search_vector,
                                      plainto_tsquery('simple', {keywordQuery})
                                  ) DESC
                                  LIMIT {candidateCount}
                                  """)
            .AsNoTracking()
            .Select(x => new RagRetrievedChunk(
                x.DocumentChunkId,
                x.SourceFileName,
                x.Content,
                x.Embedding.CosineDistance(queryVector)))
            .ToListAsync(cancellationToken);

        // 3. RRF 融合
        var scores = new Dictionary<Guid, double>();

        for (var i = 0; i < vectorResults.Count; i++)
        {
            var id = vectorResults[i].DocumentChunkId;
            scores[id] = scores.GetValueOrDefault(id) + 1.0 / (rrfK + i + 1);
        }

        for (var i = 0; i < keywordResults.Count; i++)
        {
            var id = keywordResults[i].DocumentChunkId;
            scores[id] = scores.GetValueOrDefault(id) + 1.0 / (rrfK + i + 1);
        }

        // 4. 合并结果
        var allResults = vectorResults
            .Concat(keywordResults)
            .GroupBy(x => x.DocumentChunkId)
            .Select(g =>
            {
                var item = g.First();

                return item with
                {
                    HybridScore = scores[item.DocumentChunkId]
                };
            })
            .OrderByDescending(x => x.HybridScore)
            .Take(topK)
            .ToList();

        return allResults;
    }
}