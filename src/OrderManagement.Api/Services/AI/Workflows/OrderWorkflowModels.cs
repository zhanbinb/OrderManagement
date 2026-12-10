namespace OrderManagement.Api.Services.AI.Workflows;

// Workflow 的统一输入
public sealed record OrderWorkflowInput(
    string Message,
    string OrderNumber);

// 每个并行分支的统一输出
public sealed record WorkflowBranchResult(
    string Source,
    string Content);