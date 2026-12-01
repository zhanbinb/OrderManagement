namespace OrderManagement.Api.Settings;

public sealed class EmbeddingSettings
{
    public const string SectionName = "Embedding";

    public string Provider { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public int Dimensions { get; set; }
}