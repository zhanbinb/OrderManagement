namespace OrderManagement.Api.DTOs.AI;

public class AIChatRequest
{
    public Guid? ConversationId { get; set; }

    public string Question { get; set; } = string.Empty;
}