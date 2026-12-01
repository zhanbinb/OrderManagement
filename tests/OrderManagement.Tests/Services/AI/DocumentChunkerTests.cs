using OrderManagement.Api.Services.AI.RAG.Loaders;
using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Tests.Services.AI;

public class DocumentChunkerTests
{
    [Fact]
    public void Chunk_ShouldSplitDocumentWithOverlap()
    {
        // Arrange
        var document = new KnowledgeDocument
        {
            FileName = "test.md",
            Content = new string('A', 1000)
        };

        var chunker = new DocumentChunker(
            chunkSize: 500,
            chunkOverlap: 100);

        // Act
        var chunks = chunker.Chunk(document);

        // Assert
        Assert.Equal(3, chunks.Count);

        Assert.Equal(500, chunks[0].Content.Length);
        Assert.Equal(500, chunks[1].Content.Length);
        Assert.Equal(200, chunks[2].Content.Length);

        Assert.Equal(0, chunks[0].ChunkIndex);
        Assert.Equal(1, chunks[1].ChunkIndex);
        Assert.Equal(2, chunks[2].ChunkIndex);

        Assert.All(
            chunks,
            chunk => Assert.Equal(document.Id, chunk.DocumentId));
    }
}