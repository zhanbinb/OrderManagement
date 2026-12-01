using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Models;
using OrderManagement.Api.Services.AI.RAG.Repositories;

namespace OrderManagement.Api.Services.AI.RAG.Services;

public sealed class RagIngestionService(
    IDocumentLoader documentLoader,
    IDocumentChunker documentChunker,
    IEmbeddingService embeddingService,
    IDocumentEmbeddingRepository repository)
    : IRagIngestionService
{
    public async Task<int> IngestAsync(
        string filePath,
        string sourceFileName,
        CancellationToken cancellationToken = default)
    {
        // 1. 加载文档
        var document = await documentLoader.LoadAsync(
            filePath,
            cancellationToken);

        // 2. 文档切片
        var chunks = documentChunker.Chunk(document);

        // 3. 提取文本
        var texts = chunks.Select(x => x.Content).ToList();

        if (texts.Count == 0)
            return 0;

        // 4. 批量生成 Embedding
        var vectors = await embeddingService.GenerateEmbeddingsAsync(
            texts,
            cancellationToken);

        if (vectors.Count != chunks.Count)
            throw new InvalidOperationException(
                "Embedding 数量与 Chunk 数量不一致");

        // 5. 组装向量实体
        var embeddings = chunks.Select((chunk, index) =>
        {
            var vector = vectors[index];

            if (vector.Length != 1024)
                throw new InvalidOperationException(
                    "Embedding 维度必须为 1024");

            return new DocumentChunkEmbedding
            {
                DocumentChunkId = chunk.Id,
                Content = chunk.Content,
                SourceFileName = sourceFileName,
                Embedding = new Pgvector.Vector(vector.ToArray())
            };
        }).ToList();

        // 6. 批量保存
        await repository.SaveBatchAsync(
            embeddings,
            cancellationToken);

        return embeddings.Count;
    }
}