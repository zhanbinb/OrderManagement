using Microsoft.AspNetCore.Mvc;
using OrderManagement.Api.Services.AI.RAG.Interfaces;

namespace OrderManagement.Api.Controllers;

[ApiController]
[Route("api/rag")]
public class RagController(
    IRagIngestionService ingestionService,
    IRagRetrievalService retrievalService,
    IRerankService rerankService,
    IRagQaService qaService) : ControllerBase
{
    [HttpPost("ingest")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Ingest(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            return BadRequest("请上传文件");

        if (file.Length > 5 * 1024 * 1024)
            return BadRequest("文件不能超过 5 MB");

        var extension = Path.GetExtension(file.FileName)
            .ToLowerInvariant();

        if (extension is not (".txt" or ".md"))
            return BadRequest("目前只支持 TXT 和 Markdown 文件");

        // 使用随机文件名，避免用户上传的文件名影响服务器路径
        var tempFilePath = Path.Combine(
            Path.GetTempPath(),
            $"{Guid.NewGuid()}{extension}");

        try
        {
            await using (var stream = System.IO.File.Create(tempFilePath))
            {
                await file.CopyToAsync(stream, cancellationToken);
            }
            var sourceFileName = Path.GetFileName(file.FileName);
            var chunkCount = await ingestionService.IngestAsync(
                tempFilePath,
                sourceFileName,
                cancellationToken);
            
            return Ok(new
            {
                Message = "文档入库成功",
                FileName = sourceFileName,
                ChunkCount = chunkCount
            });
        }
        finally
        {
            if (System.IO.File.Exists(tempFilePath))
                System.IO.File.Delete(tempFilePath);
        }
    }

    
    public sealed record RagSearchRequest(
        string Question,
        int TopK = 5);
    
    [HttpPost("search")]
    public async Task<IActionResult> Search(
        [FromBody] RagSearchRequest request,
        CancellationToken cancellationToken)
    {
        var results = await retrievalService.RetrieveAsync(
            request.Question,
            request.TopK * 2,
            cancellationToken);

        var rerankedResults = await rerankService.RerankAsync(
            request.Question,
            results,
            request.TopK,
            cancellationToken);

        return Ok(rerankedResults.Select(x => new
        {
            x.Content,
            x.SourceFileName,
            x.DocumentChunkId,
            x.Distance,
            x.Similarity,
            x.HybridScore,
            x.RerankScore
        }));
    }
    public sealed record RagAskRequest(
        string Question,
        int TopK = 5,
        string? ConversationId = null);

    [HttpPost("ask")]
    public async Task<IActionResult> Ask(
        [FromBody] RagAskRequest request,
        CancellationToken cancellationToken)
    {
        var result = await qaService.AskAsync(
            request.Question,
            request.TopK,
            request.ConversationId,
            cancellationToken);

        return Ok(result);
    }
}