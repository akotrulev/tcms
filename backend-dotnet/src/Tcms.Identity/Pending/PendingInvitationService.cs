namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q3's stand-in for B5's invitation service.</summary>
internal sealed class PendingInvitationService : IInvitationService
{
    public Task<InvitationIssue> IssueIfPendingAsync(
        Guid companyId, Guid userId, Guid? issuedBy, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");

    public Task<InvitationDescription?> PreviewAsync(string? secret, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");

    public Task<InvitationAcceptance> AcceptAsync(string? secret, string? password, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");
}
