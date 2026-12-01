namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed class KnowledgeDocument
{
    /// <summary>
    /// 文档唯一标识
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 原始文件名称
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// 文件类型，例如 md、txt
    /// </summary>
    public string FileExtension { get; set; } = string.Empty;

    /// <summary>
    /// 提取后的完整文本
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// 文档元数据
    /// </summary>
    public Dictionary<string, string> Metadata { get; set; } = new();

    /// <summary>
    /// 加载时间
    /// </summary>
    public DateTimeOffset LoadedAt { get; set; } = DateTimeOffset.UtcNow;
}