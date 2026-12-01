using System.Text;
using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Services.AI.RAG.Loaders;

public sealed class TextDocumentLoader : IDocumentLoader
{
    private const long MaxFileSize = 5 * 1024 * 1024;

    private static readonly HashSet<string> SupportedExtensions =
    [
        ".txt",
        ".md"
    ];

    public async Task<KnowledgeDocument> LoadAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException(
                "文件路径不能为空",
                nameof(filePath));
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(
                "知识文档不存在",
                filePath);
        }

        var fileInfo = new FileInfo(filePath);

        var extension = fileInfo.Extension.ToLowerInvariant();

        if (!SupportedExtensions.Contains(extension))
        {
            throw new NotSupportedException(
                $"暂不支持该文件类型：{extension}");
        }

        if (fileInfo.Length > MaxFileSize)
        {
            throw new InvalidOperationException(
                "文档大小不能超过 5 MB");
        }

        var content = await File.ReadAllTextAsync(
            filePath,
            Encoding.UTF8,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException(
                "文档内容不能为空");
        }

        return new KnowledgeDocument
        {
            FileName = fileInfo.Name,
            FileExtension = extension,
            Content = content,
            Metadata = new Dictionary<string, string>
            {
                ["source"] = fileInfo.Name,
                ["format"] = extension.TrimStart('.')
            }
        };
    }
}