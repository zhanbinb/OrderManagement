using System.Text.RegularExpressions;
using Microsoft.Agents.AI.Workflows;

namespace OrderManagement.Api.Services.AI.Workflows;

internal sealed class OrderWorkflowStartExecutor()
    : Executor<string, OrderWorkflowInput>("OrderWorkflowStart")
{
    public override ValueTask<OrderWorkflowInput> HandleAsync(
        string message,
        IWorkflowContext context,
        CancellationToken cancellationToken = default)
    {
        var match = Regex.Match(
            message,
            @"ORD\d+",
            RegexOptions.IgnoreCase);

        var orderNumber = match.Success
            ? match.Value.ToUpperInvariant()
            : string.Empty;

        return ValueTask.FromResult(
            new OrderWorkflowInput(message, orderNumber));
    }
}