using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Api.Services.Orders;

namespace OrderManagement.Api.Controllers;

[ApiController]
[Route("api/orders/approval")]
[Authorize]
public sealed class OrderApprovalController : ControllerBase
{
    private readonly IOrderApprovalService _approvalService;

    public OrderApprovalController(IOrderApprovalService approvalService)
    {
        _approvalService = approvalService;
    }

    [HttpPost("{operationId:guid}/confirm")]
    public async Task<IActionResult> Confirm(
        Guid operationId,
        CancellationToken cancellationToken)
    {
        var result = await _approvalService.ConfirmCancelOrderAsync(
            operationId,
            cancellationToken);

        if (!result.Success)
        {
            return Conflict(result);
        }

        return Ok(result);
    }
}