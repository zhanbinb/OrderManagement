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
}