using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using OrderManagement.Api.Services.Orders;
using OrderManagement.Api.Services.AI.RAG.Interfaces;

namespace OrderManagement.Api.Services.AI.Workflows;

public sealed class OrderWorkflowService(
    IOrderService orderService,
    IRagRetrievalService retrievalService,
    IChatClient chatClient)
{
    public async Task<string> ExecuteAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        // 1. 创建节点
        var start = new OrderWorkflowStartExecutor();

        var orderQuery = new OrderQueryExecutor(orderService);

        var knowledgeQuery = new KnowledgeQueryExecutor(
            retrievalService);

        var summary = new OrderSummaryExecutor(chatClient);

        // 2. 构建并行 Workflow
        var workflow = new WorkflowBuilder(start)
            .AddFanOutEdge(
                start,
                [orderQuery, knowledgeQuery])
            .AddFanInBarrierEdge(
                [orderQuery, knowledgeQuery],
                summary)
            .WithOutputFrom(summary)
            .Build();

        // 3. 执行
        Run run = await InProcessExecution.RunAsync(
            workflow,
            input,
            cancellationToken: cancellationToken);

        // 4. 获取最终结果
        var output = run.NewEvents
            .OfType<WorkflowOutputEvent>()
            .LastOrDefault();

        return output?.Data?.ToString()
               ?? "Workflow 没有产生输出。";
    }
}