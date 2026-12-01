
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderManagement.Api.Data;
using OrderManagement.Api.Enums;
using OrderManagement.Api.Services;
using OrderManagement.Api.Services.Orders;

namespace OrderManagement.Api.Services.AI;

public sealed class OrderTools
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<OrderTools> _logger;
    private readonly IOrderApprovalService _orderApprovalService;
    
    public Guid? LastPendingOperationId { get; set; }
    
    public OrderTools(
        ApplicationDbContext dbContext,
        ICurrentUser currentUser,
        ILogger<OrderTools> logger,
        IOrderApprovalService orderApprovalService)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _logger = logger;
        _orderApprovalService = orderApprovalService;
    }

    [Description("根据订单编号查询当前登录用户自己的订单状态。")]
    public async Task<string> GetOrderStatusAsync(
        [Description("需要查询的订单编号，例如 ORD20261102001")]
        string orderNo,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated)
        {
            _logger.LogWarning("未登录用户尝试调用订单查询工具");
            return "当前用户未登录，无法查询订单。";
        }

        var userId = _currentUser.UserId;

        if (string.IsNullOrWhiteSpace(userId))
        {
            _logger.LogWarning("当前登录用户缺少用户 ID Claim");
            return "无法获取当前用户身份，暂时无法查询订单。";
        }

        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation(
            "开始查询订单，用户 ID：{UserId}，订单编号：{OrderNo}",
            userId,
            orderNo);

        try
        {
            var order = await _dbContext.Orders
                .AsNoTracking()
                .Where(x =>
                    x.OrderNo == orderNo &&
                    x.OwnerUserId == userId)
                .Select(x => new
                {
                    x.OrderNo,
                    x.Status
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (order == null)
            {
                _logger.LogWarning(
                    "订单不存在或不属于当前用户，用户 ID：{UserId}，订单编号：{OrderNo}",
                    userId,
                    orderNo);

                return "没有找到该订单，或当前用户无权查看该订单。";
            }

            var statusText = order.Status switch
            {
                OrderStatus.Pending => "待支付",
                OrderStatus.Paid => "已支付",
                OrderStatus.Canceled => "已取消",
                _ => order.Status.ToString()
            };

            _logger.LogInformation(
                "订单查询成功，用户 ID：{UserId}，订单编号：{OrderNo}，耗时：{ElapsedMs} ms",
                userId,
                order.OrderNo,
                stopwatch.ElapsedMilliseconds);

            return $"订单编号：{order.OrderNo}，订单状态：{statusText}";
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "订单查询失败，用户 ID：{UserId}，订单编号：{OrderNo}",
                userId,
                orderNo);

            throw;
        }
    }
    
    
    
    [Description("根据订单编号查询当前登录用户自己的订单详细信息，包括订单金额、状态和创建时间。")]
    public async Task<string> GetOrderDetailAsync(
        [Description("需要查询的订单编号")]
        string orderNo,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated ||
            string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            return "当前用户未登录，无法查询订单。";
        }

        var userId = _currentUser.UserId;

        var order = await _dbContext.Orders
            .AsNoTracking()
            .Where(x =>
                x.OrderNo == orderNo &&
                x.OwnerUserId == userId)
            .Select(x => new
            {
                x.OrderNo,
                x.CustomerName,
                x.TotalAmount,
                x.Status,
                x.CreatedAt
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (order == null)
        {
            return "没有找到该订单，或当前用户无权查看该订单。";
        }

        var statusText = order.Status switch
        {
            OrderStatus.Pending => "待支付",
            OrderStatus.Paid => "已支付",
            OrderStatus.Canceled => "已取消",
            _ => order.Status.ToString()
        };

        return $"""
                订单编号：{order.OrderNo}
                客户名称：{order.CustomerName}
                订单金额：{order.TotalAmount:F2}
                订单状态：{statusText}
                创建时间：{order.CreatedAt:yyyy-MM-dd HH:mm:ss}
                """;
    }

    [Description("统计当前登录用户拥有的订单总数量。")]
    public async Task<string> GetMyOrderCountAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated ||
            string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            return "当前用户未登录，无法统计订单。";
        }

        var userId = _currentUser.UserId;

        var count = await _dbContext.Orders
            .CountAsync(
                x => x.OwnerUserId == userId,
                cancellationToken);

        return $"当前用户的订单总数量为：{count}";
    }
    
    [Description("为当前登录用户创建订单取消申请。只创建待审批申请，不会直接取消订单。")]
    public async Task<string> RequestCancelOrderAsync(
        [Description("需要申请取消的订单编号，例如 ORD20261102001")]
        string orderNo)
    {
        var operationId = await _orderApprovalService.RequestCancelOrderAsync(
            orderNo);

        LastPendingOperationId = operationId;
        _logger.LogInformation(
            "AI 创建订单取消申请成功。OrderNo={OrderNo}, OperationId={OperationId}",
            orderNo,
            operationId);
        
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            success = true,
            operationId,
            orderNo,
            message = "取消申请创建成功，请用户确认后执行。"
        });
    }
}
