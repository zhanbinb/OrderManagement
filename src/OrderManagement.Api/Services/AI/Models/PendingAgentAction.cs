namespace OrderManagement.Api.Services.AI.Models;

public sealed record PendingAgentAction(
    string OperationId,
    string UserId,
    string SessionId,
    string OrderNumber,
    string ActionType,
    DateTime CreatedAt);