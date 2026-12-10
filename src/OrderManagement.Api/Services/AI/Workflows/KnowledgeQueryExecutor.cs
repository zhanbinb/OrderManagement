using Microsoft.Agents.AI.Workflows;
using OrderManagement.Api.Services.AI.RAG.Interfaces;

namespace OrderManagement.Api.Services.AI.Workflows;

internal sealed class KnowledgeQueryExecutor(
    IRagRetrievalService retrievalService)
    : Executor<OrderWorkflowInput, WorkflowBranchResult>("KnowledgeQuery")
{
    public override async ValueTask<WorkflowBranchResult> HandleAsync(
        OrderWorkflowInput input,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        var chunks = await retrievalService.RetrieveAsync(
            input.Message,
            topK: 3,
            cancellationToken);

        if (chunks.Count == 0)
        {
            return new WorkflowBranchResult(
                "知识库查询",
                "知识库中没有检索到相关规则。");
        }

        var content = string.Join(
            "\n\n",
            chunks.Select(x =>
                $"来源：{x.SourceFileName}\n{x.Content}"));

        return new WorkflowBranchResult(
            "知识库查询",
            content);
    }
}