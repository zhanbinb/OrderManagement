
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Settings;

namespace OrderManagement.Api.Services.AI.RAG.Services;

public sealed class OpenAiCompatibleEmbeddingService(
    HttpClient httpClient,
    IOptions<EmbeddingSettings> options) : IEmbeddingService
{
    private readonly EmbeddingSettings _settings = options.Value;

    public async Task<ReadOnlyMemory<float>> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        var result = await GenerateEmbeddingsAsync(
            new[] { text }, cancellationToken);

        return result[0];
    }

    public async Task<IReadOnlyList<ReadOnlyMemory<float>>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default)
    {
        if (texts.Count == 0)
            return Array.Empty<ReadOnlyMemory<float>>();

        if (string.IsNullOrWhiteSpace(_settings.ApiKey) ||
            string.IsNullOrWhiteSpace(_settings.BaseUrl) ||
            string.IsNullOrWhiteSpace(_settings.Model))
        {
            throw new InvalidOperationException("Embedding 配置不完整");
        }

        var results = new List<ReadOnlyMemory<float>>();

        // 控制单次 Embedding 请求的文本数量
        const int batchSize = 10;

        for (var i = 0; i < texts.Count; i += batchSize)
        {
            var batch = texts.Skip(i)
                .Take(batchSize)
                .ToArray();

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"{_settings.BaseUrl.TrimEnd('/')}/embeddings");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", _settings.ApiKey);

            request.Content = JsonContent.Create(new
            {
                model = _settings.Model,
                input = batch,
                //dimensions = _settings.Dimensions
                encoding_format = "float"
            });

            using var response = await httpClient.SendAsync(
                request, cancellationToken);

            var responseContent = await response.Content.ReadAsStringAsync(
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Embedding API 调用失败：{(int)response.StatusCode}，{responseContent}");
            }

            using var json = JsonDocument.Parse(responseContent);

            var data = json.RootElement.GetProperty("data")
                .EnumerateArray()
                .OrderBy(x => x.GetProperty("index").GetInt32());

            foreach (var item in data)
            {
                var vector = item.GetProperty("embedding")
                    .EnumerateArray()
                    .Select(x => x.GetSingle())
                    .ToArray();

                if (vector.Length != _settings.Dimensions)
                {
                    throw new InvalidOperationException(
                        $"Embedding 维度错误：配置为 {_settings.Dimensions}，实际为 {vector.Length}");
                }

                results.Add(vector);
            }

            if (results.Count < i + batch.Length)
            {
                throw new InvalidOperationException(
                    "Embedding API 返回的向量数量不足");
            }
        }

        return results;
    }
}
