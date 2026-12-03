using OrderManagement.Api.Services.AI.Models;

namespace OrderManagement.Api.Services.AI.Store;

public interface IAgentActionStore
{
    Task SaveAsync(
        PendingAgentAction action,
        CancellationToken cancellationToken = default);

    Task<PendingAgentAction?> GetAsync(
        string operationId,
        CancellationToken cancellationToken = default);

    Task<PendingAgentAction?> GetPendingAsync(
        string userId,
        string sessionId,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        string operationId,
        CancellationToken cancellationToken = default);
}