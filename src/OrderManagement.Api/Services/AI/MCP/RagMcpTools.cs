using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;
using OrderManagement.Api.Services.AI.RAG.Interfaces;

namespace OrderManagement.Api.Services.AI.MCP;

[McpServerToolType]
public sealed class RagMcpTools(
    IRagRetrievalService retrievalService,
    IRerankService rerankService,ILogger<RagMcpTools> logger)
{
    [McpServerTool]
    [Description("搜索订单管理知识库，查询订单规则、业务流程、操作说明等知识。遇到业务规则类问题时调用此工具。")]
    public async Task<string> SearchKnowledgeAsync(
        [Description("需要查询的业务问题")] string question,
        [Description("返回的知识片段数量，默认5，最大10")] int topK = 5,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "MCP Tool SearchKnowledgeAsync called. Question: {Question}",
            question);
        if (string.IsNullOrWhiteSpace(question))
            return "查询问题不能为空。";

        topK = Math.Clamp(topK, 1, 10);

        // 第一步：Hybrid Search
        var results = await retrievalService.RetrieveAsync(
            question,
            topK * 2,
            cancellationToken);

        if (results.Count == 0)
            return "知识库中没有找到相关内容。";

        // 第二步：Rerank
        var rerankedResults = await rerankService.RerankAsync(
            question,
            results,
            topK,
            cancellationToken);

        if (rerankedResults.Count == 0)
            return "知识库中没有找到相关内容。";

        // 第三步：返回知识片段给 Agent
        var data = rerankedResults.Select(x => new
        {
            x.Content,
            x.SourceFileName,
            x.RerankScore
        });

        return JsonSerializer.Serialize(data);
    }
}