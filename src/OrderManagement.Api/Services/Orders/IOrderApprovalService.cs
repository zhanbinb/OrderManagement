using OrderManagement.Api.DTOs.Orders;

namespace OrderManagement.Api.Services.Orders;

public interface IOrderApprovalService
{
    Task<Guid> RequestCancelOrderAsync(
        string orderNo,
        CancellationToken cancellationToken = default);
    
    Task<CancelOrderApprovalResult> ConfirmCancelOrderAsync(
        Guid operationId,
        CancellationToken cancellationToken = default);
}