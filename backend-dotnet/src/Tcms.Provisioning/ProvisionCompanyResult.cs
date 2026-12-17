namespace Tcms.Provisioning;

/// <summary>
/// What provisioning did, part by part: a top-up run and a fresh one are both successes and must not read alike. Each
/// <c>…Created</c> answers "did this run create it, or was it already there".
/// </summary>
/// <param name="BaselineGrantsCreated">Members who gained the <c>company:read</c> baseline on this run: 1 on a fresh
/// company, 0 on a healthy re-run, otherwise the repair an operator re-ran for.</param>
/// <param name="InvitationLink">Only when this run minted the token; an outstanding one is stored as a digest and cannot
/// be reprinted.</param>
/// <param name="InvitationExpiry">When the outstanding invitation lapses, whoever minted it; null once accepted.</param>
internal sealed record ProvisionCompanyResult(
    Guid CompanyId,
    bool CompanyCreated,
    Guid AdminUserId,
    bool AdminUserCreated,
    bool MembershipCreated,
    bool AdminGrantCreated,
    int BaselineGrantsCreated,
    Guid? ProjectId,
    bool ProjectCreated,
    string? InvitationLink,
    DateTimeOffset? InvitationExpiry)
{
    /// <summary>This run changed nothing. A fresh invitation or a repaired baseline is a change.</summary>
    public bool WasNoOp =>
        !CompanyCreated && !AdminUserCreated && !MembershipCreated && !AdminGrantCreated
        && BaselineGrantsCreated == 0 && !ProjectCreated && InvitationLink is null;
}
