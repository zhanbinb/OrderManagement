namespace OrderManagement.Api.DTOs.Orders;

public sealed class CancelOrderRequest
{
    public string OrderNo { get; set; } = string.Empty;
}