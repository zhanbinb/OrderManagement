using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Models;
using Pgvector;

namespace OrderManagement.Api.Services.AI.RAG.Services;

public sealed class RagRetrievalService(
    IEmbeddingService embeddingService,
    IDocumentEmbeddingRepository repository)
    : IRagRetrievalService
{
    private const int ExpectedDimensions = 1024;
    private const double SimilarityThreshold = 0.60;

    public async Task<IReadOnlyList<RagRetrievedChunk>> RetrieveAsync(
        string question,
        int topK = 5,
        CancellationToken cancellationToken = default)
    {
        // 1. 参数验证
        if (string.IsNullOrWhiteSpace(question))
        {
            throw new ArgumentException(
                "用户问题不能为空",
                nameof(question));
        }

        if (topK <= 0 || topK > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(topK));
        }

        // 2. 将用户问题转换成向量
        ReadOnlyMemory<float> embedding =
            await embeddingService.GenerateEmbeddingAsync(
                question,
                cancellationToken);

        // 3. 验证向量维度
        if (embedding.Length != ExpectedDimensions)
        {
            throw new InvalidOperationException(
                $"Embedding 维度错误，预期 {ExpectedDimensions}，实际 {embedding.Length}");
        }

        // 4. 转换成 pgvector 类型
        var queryVector = new Vector(embedding.ToArray());

        // 5. 执行相似度检索
        // var results= await repository.SearchSimilarAsync(
        //     queryVector,
        //     topK,
        //     cancellationToken);
        
        // Hybrid Search
        var results = await repository.HybridSearchAsync(
            queryVector,
            question,
            topK,
            cancellationToken);

        return results.Where(x => x.Similarity >= SimilarityThreshold).ToList();
    }
}