using Microsoft.Agents.AI.Workflows;

namespace OrderManagement.Api.Services.AI.Workflows;

internal sealed class OrderResultExecutor()
    : Executor<string, string>("OrderResult")
{
    public override ValueTask<string> HandleAsync(
        string orderNumber,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        var result = string.IsNullOrWhiteSpace(orderNumber)
            ? "未识别到订单编号，请检查输入。"
            : $"已成功提取订单编号：{orderNumber}";

        return ValueTask.FromResult(result);
    }
}