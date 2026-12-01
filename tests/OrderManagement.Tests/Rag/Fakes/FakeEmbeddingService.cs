using OrderManagement.Api.Services.AI.RAG.Interfaces;

namespace OrderManagement.Tests.Rag.Fakes;

public sealed class FakeEmbeddingService : IEmbeddingService
{
    private readonly float[] _vector;

    public FakeEmbeddingService(float[] vector)
    {
        _vector = vector;
    }

    public Task<ReadOnlyMemory<float>> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(
            new ReadOnlyMemory<float>(_vector));
    }

    public Task<IReadOnlyList<ReadOnlyMemory<float>>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ReadOnlyMemory<float>> results = texts
            .Select(_ => new ReadOnlyMemory<float>(_vector))
            .ToList();

        return Task.FromResult(results);
    }
}