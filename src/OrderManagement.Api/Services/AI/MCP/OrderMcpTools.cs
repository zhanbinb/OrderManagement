using System.ComponentModel;
using ModelContextProtocol.Server;

namespace OrderManagement.Api.Services.AI.MCP;

[McpServerToolType]
public class OrderMcpTools(ILogger<OrderMcpTools> logger)
{
    [McpServerTool]
    [Description("根据订单编号查询订单状态")]
    public async Task<string> GetOrderStatusAsync(
        [Description("订单编号，例如 ORD20261102001")]
        string orderNumber,
        OrderTools orderTools)
    {
        logger.LogInformation(
            "MCP Tool GetOrderStatusAsync called. OrderNumber: {OrderNumber}",
            orderNumber);
        return await orderTools.GetOrderStatusAsync(orderNumber);
    }
}