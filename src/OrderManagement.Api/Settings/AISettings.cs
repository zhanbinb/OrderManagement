namespace OrderManagement.Api.Settings;

public class AISettings
{
    public const string SectionName = "AI";
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
}