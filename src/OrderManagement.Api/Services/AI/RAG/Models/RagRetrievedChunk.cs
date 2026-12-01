namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed record RagRetrievedChunk(
    Guid DocumentChunkId,
    string SourceFileName,
    string Content,
    double Distance)
{
    // pgvector 的 CosineDistance = 1 - CosineSimilarity
    public double Similarity => 1 - Distance;
}