using Tcms.Identity.Persistence;

namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q1's stand-in for B2's account repository.</summary>
internal sealed class PendingAppUserRepository : IAppUserRepository
{
    public Task<AppUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task<AppUser?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task InviteAsync(Guid userId, string email, string canonicalName, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");
}
