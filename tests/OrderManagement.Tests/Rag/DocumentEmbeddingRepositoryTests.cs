using Microsoft.EntityFrameworkCore;
using OrderManagement.Api.Data;
using OrderManagement.Api.Services.AI.RAG.Repositories;
using Pgvector;

namespace OrderManagement.Tests.Rag;

public class DocumentEmbeddingRepositoryTests
{
    [Fact]
    public async Task SearchSimilarAsync_ShouldReturnNearestVectorFirst()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(
                "Host=localhost;Port=5432;Database=OrderManagementDb;Username=postgres;Password=OrderDev@2026",
                npgsql => npgsql.UseVector())
            .Options;

        await using var dbContext = new ApplicationDbContext(options);

        var repository = new DocumentEmbeddingRepository(dbContext);

        var queryVector = new Vector(
            new float[] { 1.0f }
                .Concat(new float[1023])
                .ToArray());

        // Act
        var results = await repository.SearchSimilarAsync(
            queryVector,
            topK: 5);

        // Assert
        Assert.NotEmpty(results);

        Assert.Equal(
            "rag-test-order.txt",
            results[0].SourceFileName);
    }
}