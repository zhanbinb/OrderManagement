using Pgvector;

namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed class DocumentChunkEmbedding
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid DocumentChunkId { get; set; }

    public string Content { get; set; } = string.Empty;

    public string SourceFileName { get; set; } = string.Empty;

    public Vector Embedding { get; set; } = new(new float[1024]);

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}