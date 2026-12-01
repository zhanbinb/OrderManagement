using OrderManagement.Api.Enums;

namespace OrderManagement.Api.Entities;

public class PendingOperation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // 发起操作的用户 ID
    public string UserId { get; set; } = string.Empty;

    // 操作类型，例如 CancelOrder
    public string OperationType { get; set; } = string.Empty;

    // 关联的订单数据库主键
    public int ResourceId { get; set; }

    // 操作状态
    public PendingOperationStatus Status { get; set; }
        = PendingOperationStatus.Pending;

    // 操作请求创建时间
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // 审批过期时间
    public DateTime ExpiresAt { get; set; }

    // 审批时间
    public DateTime? ConfirmedAt { get; set; }
}