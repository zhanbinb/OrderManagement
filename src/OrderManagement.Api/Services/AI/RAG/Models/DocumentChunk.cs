namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed class DocumentChunk
{
    /// <summary>
    /// Chunk 唯一标识
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 所属原始文档 ID
    /// </summary>
    public Guid DocumentId { get; set; }

    /// <summary>
    /// 当前 Chunk 序号，从 0 开始
    /// </summary>
    public int ChunkIndex { get; set; }

    /// <summary>
    /// Chunk 文本内容
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// 原始文档名称
    /// </summary>
    public string SourceFileName { get; set; } = string.Empty;

    /// <summary>
    /// 元数据
    /// </summary>
    public Dictionary<string, string> Metadata { get; set; } = new();
}