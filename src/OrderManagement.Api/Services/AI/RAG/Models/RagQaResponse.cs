namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed record RagQaResponse(
    string Question,
    string Answer,
    IReadOnlyList<RagSource> Sources);

public sealed record RagSource(
    string SourceFileName,
    Guid DocumentChunkId,
    string Content);