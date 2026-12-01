using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Loaders;

public sealed class DocumentChunker : IDocumentChunker
{
    private readonly int _chunkSize;
    private readonly int _chunkOverlap;

    public DocumentChunker(
        int chunkSize = 500,
        int chunkOverlap = 100)
    {
        if (chunkSize <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(chunkSize));
        }

        if (chunkOverlap < 0 || chunkOverlap >= chunkSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(chunkOverlap),
                "ChunkOverlap 必须大于等于 0 且小于 ChunkSize");
        }

        _chunkSize = chunkSize;
        _chunkOverlap = chunkOverlap;
    }

    public IReadOnlyList<DocumentChunk> Chunk(
        KnowledgeDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.IsNullOrWhiteSpace(document.Content))
        {
            return Array.Empty<DocumentChunk>();
        }

        var chunks = new List<DocumentChunk>();

        var content = document.Content;
        var step = _chunkSize - _chunkOverlap;

        var chunkIndex = 0;

        for (var start = 0; start < content.Length; start += step)
        {
            var length = Math.Min(
                _chunkSize,
                content.Length - start);

            var chunkContent = content.Substring(start, length);

            chunks.Add(new DocumentChunk
            {
                DocumentId = document.Id,
                ChunkIndex = chunkIndex++,
                Content = chunkContent,
                SourceFileName = document.FileName,
                Metadata = new Dictionary<string, string>(
                    document.Metadata)
            });
        }

        return chunks;
    }
}