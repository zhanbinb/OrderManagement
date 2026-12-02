public sealed record RagRetrievedChunk(
    Guid DocumentChunkId,
    string SourceFileName,
    string Content,
    double? Distance,
    double HybridScore = 0)
{
    public double? Similarity =>
        Distance.HasValue ? 1 - Distance.Value : null;

    public double? RerankScore { get; init; }
}