namespace OrderManagement.Api.DTOs.Orders;

public sealed class CancelOrderApprovalResult
{
    public Guid OperationId { get; set; }

    public bool Success { get; set; }

    public string Message { get; set; } = string.Empty;
}