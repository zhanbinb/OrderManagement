using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using OrderManagement.Api.Data;
using OrderManagement.Api.Services.AI.RAG.Repositories;
using OrderManagement.Api.Services.AI.RAG.Services;
using OrderManagement.Tests.Rag.Fakes;
using Pgvector;

namespace OrderManagement.Tests.Rag;

public class RagRetrievalServiceTests
{
    [Fact]
    public async Task RetrieveAsync_ShouldReturnMostSimilarDocumentFirst()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile(
                "appsettings.Testing.json",
                optional: false,
                reloadOnChange: false)
            .Build();

        var connectionString =
            configuration["RAG_TEST_CONNECTION"]
            ?? throw new InvalidOperationException(
                "缺少 RAG_TEST_CONNECTION 配置");

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql => npgsql.UseVector())
            .Options;

        await using var dbContext = new ApplicationDbContext(options);

        var repository = new DocumentEmbeddingRepository(dbContext);

        // 模拟用户问题对应的向量
        var queryVector = new float[1024];
        queryVector[0] = 1.0f;

        var fakeEmbeddingService = new FakeEmbeddingService(queryVector);

        var ragService = new RagRetrievalService(
            fakeEmbeddingService,
            repository);

        // Act
        var results = await ragService.RetrieveAsync(
            "如何查询订单状态？",
            topK: 3);

        // Assert
        Assert.NotEmpty(results);

        Assert.Equal(
            "rag-test-order.txt",
            results[0].SourceFileName);

        Assert.Equal(3, results.Count);
    }
}