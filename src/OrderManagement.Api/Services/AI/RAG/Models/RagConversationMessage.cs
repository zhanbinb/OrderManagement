namespace OrderManagement.Api.Services.AI.RAG.Models;

public sealed record RagConversationMessage(
    string Role,
    string Content,
    DateTime CreatedAt);