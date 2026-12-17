namespace Tcms.Identity;

/// <summary>
/// Delivers an invitation to the person it names — the Java <c>InvitationMailer</c>: SMTP when a relay is configured, a
/// loud no-op when one is not. Two implementations rather than one class with an <c>if</c>, so "no relay" is a named state.
/// </summary>
internal interface IInvitationMailer
{
    /// <summary>
    /// Sends, or reports why it could not. <strong>Never throws</strong> for a delivery problem: it runs after the issuing
    /// transaction committed, so there is nothing left to roll back, and the invitation is valid either way.
    /// </summary>
    Task<InvitationDelivery> SendAsync(InvitationMessage message, CancellationToken cancellationToken);
}
