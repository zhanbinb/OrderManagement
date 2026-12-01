namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed class RagSettings
{
    public const string SectionName = "RAG";

    public double MinimumSimilarity { get; set; } = 0.6;
}