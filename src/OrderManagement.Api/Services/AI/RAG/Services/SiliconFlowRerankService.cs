using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Models;
using OrderManagement.Api.Settings;

namespace OrderManagement.Api.Services.AI.RAG.Services;

public sealed class SiliconFlowRerankService(
    HttpClient httpClient,
    IOptions<EmbeddingSettings> embeddingOptions,
    IOptions<RerankSettings> rerankOptions,
    ILogger<SiliconFlowRerankService> logger)
    : IRerankService
{
    private readonly EmbeddingSettings _embedding =
        embeddingOptions.Value;

    private readonly RerankSettings _rerank =
        rerankOptions.Value;

    public async Task<IReadOnlyList<RagRetrievedChunk>> RerankAsync(
        string question,
        IReadOnlyList<RagRetrievedChunk> documents,
        int? topN = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(question))
            throw new ArgumentException("问题不能为空", nameof(question));

        if (documents.Count == 0)
            return [];

        var request = new RerankRequest(
            _rerank.Model,
            question,
            documents.Select(x => x.Content).ToArray(),
            Math.Min(topN ?? _rerank.TopN, documents.Count));

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_embedding.BaseUrl.TrimEnd('/')}/rerank");

        httpRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", _embedding.ApiKey);

        httpRequest.Content = JsonContent.Create(request);

        using var response = await httpClient.SendAsync(
            httpRequest,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<RerankResponse>(
            cancellationToken: cancellationToken);

        if (result?.Results is null)
            throw new InvalidOperationException("Rerank API 返回结果为空");

        logger.LogInformation(
            "Rerank completed. InputCount={InputCount}, OutputCount={OutputCount}",
            documents.Count,
            result.Results.Count);
        
        foreach (var item in result.Results)
        {
            logger.LogInformation(
                "Rerank result: Index={Index}, RelevanceScore={Score}",
                item.Index,
                item.RelevanceScore);
        }
        
        return result.Results
            .Where(x => x.Index >= 0 && x.Index < documents.Count)
            .OrderByDescending(x => x.RelevanceScore)
            .Select(x => documents[x.Index] with
            {
                RerankScore = x.RelevanceScore
            })
            .Take(request.TopN)
            .ToList();
    }

    private sealed record RerankRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("query")] string Query,
        [property: JsonPropertyName("documents")] string[] Documents,
        [property: JsonPropertyName("top_n")] int TopN);

    private sealed class RerankResponse
    {
        [JsonPropertyName("results")]
        public List<RerankItem> Results { get; set; } = [];
    }

    private sealed class RerankItem
    {
        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("relevance_score")]
        public double RelevanceScore { get; set; }
    }
}