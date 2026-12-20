using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>Inviting a colleague into the company. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IMembershipInviteService
{
    Task<MembershipInvite> InviteAsync(Guid callerId, UserInvitationInput input, CancellationToken cancellationToken);
}
