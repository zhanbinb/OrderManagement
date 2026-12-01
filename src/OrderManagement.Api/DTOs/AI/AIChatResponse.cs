namespace OrderManagement.Api.DTOs.AI;

public class AIChatResponse
{
    public Guid ConversationId { get; set; }

    public string Answer { get; set; } = string.Empty;
    
    public Guid? PendingOperationId { get; set; }
}