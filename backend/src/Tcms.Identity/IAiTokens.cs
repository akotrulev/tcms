using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// The <c>api_token</c> rows AI work is audited under (plan 039), and the two things an assistant token may ask about itself.
/// Every call is in the scope's company; the writes save, and join a transaction the caller holds.
/// </summary>
public interface IAiTokens
{
    /// <summary>The person's one live in-app row for <paramref name="projectId"/> (or for no project), made on first use.</summary>
    Task<Guid> InAppAsync(Guid userId, Guid? projectId, CancellationToken cancellationToken);

    /// <summary>
    /// The project's one live server-agent row, made if there is none. The caller serializes writes for the project.
    /// </summary>
    Task<Guid> ServerAgentAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>Revokes the project's server-agent row, so every credential naming it stops; nothing when there is none.</summary>
    Task RevokeServerAgentAsync(Guid projectId, Guid actorId, CancellationToken cancellationToken);

    /// <summary>The assistant token <paramref name="tokenId"/> names, or null when it is not a person's assistant token.</summary>
    Task<CurrentAssistant?> CurrentAssistantAsync(Guid tokenId, CancellationToken cancellationToken);

    /// <summary>Revokes the assistant token <paramref name="tokenId"/>; false when it is not one of the caller's.</summary>
    Task<bool> RevokeAssistantAsync(Guid callerId, Guid tokenId, CancellationToken cancellationToken);
}
