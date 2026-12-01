using Microsoft.EntityFrameworkCore;
using OrderManagement.Api.Data;
using OrderManagement.Api.DTOs.Orders;
using OrderManagement.Api.Entities;
using OrderManagement.Api.Enums;

namespace OrderManagement.Api.Services.Orders;

public sealed class OrderApprovalService : IOrderApprovalService
{
    private const string CancelOrderOperation = "CancelOrder";

    private readonly ApplicationDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<OrderApprovalService> _logger;

    public OrderApprovalService(
        ApplicationDbContext dbContext,
        ICurrentUser currentUser,
        ILogger<OrderApprovalService> logger)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Guid> RequestCancelOrderAsync(
        string orderNo,
        CancellationToken cancellationToken = default)
    {
        // 1. 验证用户身份
        if (!_currentUser.IsAuthenticated ||
            string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            throw new UnauthorizedAccessException("用户尚未登录。");
        }

        if (string.IsNullOrWhiteSpace(orderNo))
        {
            throw new ArgumentException("订单编号不能为空。", nameof(orderNo));
        }

        var userId = _currentUser.UserId;

        // 2. 查询当前用户自己的订单，防止越权
        var order = await _dbContext.Orders
            .SingleOrDefaultAsync(
                x => x.OrderNo == orderNo && x.OwnerUserId == userId,
                cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("订单不存在或无权操作。");
        }

        // 3. 只有待支付订单允许申请取消
        if (order.Status != OrderStatus.Pending)
        {
            throw new InvalidOperationException(
                $"当前订单状态为 {order.Status}，不允许申请取消。");
        }

        var now = DateTime.UtcNow;

        // 4. 防止同一订单重复创建有效的待审批申请
        var existingOperation = await _dbContext.PendingOperations
            .FirstOrDefaultAsync(
                x => x.UserId == userId
                     && x.OperationType == CancelOrderOperation
                     && x.ResourceId == order.Id
                     && x.Status == PendingOperationStatus.Pending
                     && x.ExpiresAt > now,
                cancellationToken);

        if (existingOperation is not null)
        {
            _logger.LogInformation(
                "订单 {OrderNo} 已存在待审批申请 {OperationId}",
                orderNo,
                existingOperation.Id);

            return existingOperation.Id;
        }

        // 5. 创建待审批记录，不修改订单状态
        var operation = new PendingOperation
        {
            UserId = userId,
            OperationType = CancelOrderOperation,
            ResourceId = order.Id,
            Status = PendingOperationStatus.Pending,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(15)
        };

        _dbContext.PendingOperations.Add(operation);

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "用户 {UserId} 为订单 {OrderNo} 创建取消申请 {OperationId}",
            userId,
            orderNo,
            operation.Id);

        return operation.Id;
    }

public async Task<CancelOrderApprovalResult> ConfirmCancelOrderAsync(
    Guid operationId,
    CancellationToken cancellationToken = default)
{
    if (!_currentUser.IsAuthenticated ||
        string.IsNullOrWhiteSpace(_currentUser.UserId))
    {
        throw new UnauthorizedAccessException("用户尚未登录。");
    }

    var userId = _currentUser.UserId;
    var now = DateTime.UtcNow;

    await using var transaction =
        await _dbContext.Database.BeginTransactionAsync(cancellationToken);

    // 1. 查询当前用户自己的取消申请
    var operation = await _dbContext.PendingOperations
        .FirstOrDefaultAsync(
            x => x.Id == operationId
                 && x.UserId == userId
                 && x.OperationType == "CancelOrder",
            cancellationToken);

    if (operation is null)
    {
        return new CancelOrderApprovalResult
        {
            OperationId = operationId,
            Success = false,
            Message = "审批申请不存在或无权操作。"
        };
    }

    // 2. 已执行过：幂等返回，不重复取消
    if (operation.Status == PendingOperationStatus.Executed)
    {
        return new CancelOrderApprovalResult
        {
            OperationId = operationId,
            Success = true,
            Message = "该取消申请已经执行，无需重复操作。"
        };
    }

    // 3. 检查审批状态
    if (operation.Status != PendingOperationStatus.Pending)
    {
        return new CancelOrderApprovalResult
        {
            OperationId = operationId,
            Success = false,
            Message = $"当前申请状态为 {operation.Status}，不能确认。"
        };
    }

    // 4. 检查有效期
    if (operation.ExpiresAt <= now)
    {
        operation.Status = PendingOperationStatus.Expired;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new CancelOrderApprovalResult
        {
            OperationId = operationId,
            Success = false,
            Message = "审批申请已过期，请重新发起。"
        };
    }

    // 5. 原子地抢占待处理申请，防止重复确认
    var claimed = await _dbContext.PendingOperations
        .Where(x =>
            x.Id == operationId
            && x.UserId == userId
            && x.Status == PendingOperationStatus.Pending
            && x.ExpiresAt > now)
        .ExecuteUpdateAsync(
            setters => setters
                .SetProperty(
                    x => x.Status,
                    PendingOperationStatus.Executed)
                .SetProperty(
                    x => x.ConfirmedAt,
                    now),
            cancellationToken);

    if (claimed != 1)
    {
        await transaction.RollbackAsync(cancellationToken);

        return new CancelOrderApprovalResult
        {
            OperationId = operationId,
            Success = false,
            Message = "申请状态已发生变化，请刷新后重试。"
        };
    }

    // 6. 根据订单 ID、用户 ID、订单状态执行条件更新
    var affectedRows = await _dbContext.Orders
        .Where(x =>
            x.Id == operation.ResourceId
            && x.OwnerUserId == userId
            && x.Status == OrderStatus.Pending)
        .ExecuteUpdateAsync(
            setters => setters
                .SetProperty(x => x.Status, OrderStatus.Canceled)
                .SetProperty(x => x.UpdatedAt, now),
            cancellationToken);

    if (affectedRows != 1)
    {
        // 订单更新失败，回滚前面的审批状态更新
        await transaction.RollbackAsync(cancellationToken);

        return new CancelOrderApprovalResult
        {
            OperationId = operationId,
            Success = false,
            Message = "订单状态已发生变化，取消操作未执行。"
        };
    }

    // 7. 两项更新都成功，统一提交
    await transaction.CommitAsync(cancellationToken);

    _logger.LogInformation(
        "用户 {UserId} 确认并执行订单取消，OperationId={OperationId}",
        userId,
        operationId);

    return new CancelOrderApprovalResult
    {
        OperationId = operationId,
        Success = true,
        Message = "订单已成功取消。"
    };
}
}