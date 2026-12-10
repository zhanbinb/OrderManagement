using Microsoft.Agents.AI.Workflows;
using OrderManagement.Api.Services.Orders;

namespace OrderManagement.Api.Services.AI.Workflows;

internal sealed class OrderQueryExecutor(
    IOrderService orderService)
    : Executor<OrderWorkflowInput, WorkflowBranchResult>("OrderQuery")
{
    public override async ValueTask<WorkflowBranchResult> HandleAsync(
        OrderWorkflowInput input,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.OrderNumber))
        {
            return new WorkflowBranchResult(
                "订单查询",
                "未识别到订单编号。");
        }

        var order = await orderService.GetByOrderNumberAsync(
            input.OrderNumber);

        if (order is null)
        {
            return new WorkflowBranchResult(
                "订单查询",
                $"订单 {input.OrderNumber} 不存在。");
        }

        return new WorkflowBranchResult(
            "订单查询",
            $"""
             订单编号：{order.OrderNo}
             客户：{order.CustomerName}
             金额：{order.TotalAmount}
             状态：{order.Status}
             """);
    }
}