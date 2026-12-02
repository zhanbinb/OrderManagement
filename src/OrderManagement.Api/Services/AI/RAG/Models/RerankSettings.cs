namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed class RerankSettings
{
    public const string SectionName = "Rerank";

    public string Model { get; set; } =
        "BAAI/bge-reranker-v2-m3";

    public int TopN { get; set; } = 5;
}