namespace OrderManagement.Api.Services.AI.RAG.Interfaces;

public interface IRagIngestionService
{
    Task<int> IngestAsync(
        string filePath,
        string sourceFileName,
        CancellationToken cancellationToken = default);
}