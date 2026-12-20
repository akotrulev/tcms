using Tcms.Identity.Persistence;

namespace Tcms.Identity;

/// <summary>Accounts, instance-wide — the Java <c>AppUserRepository</c>. The email is <c>citext</c>: compared without case, stored as typed.</summary>
public interface IAppUserRepository
{
    Task<AppUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<AppUser?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>Saves an INVITED account and flushes, so a duplicate address fails here.</summary>
    Task InviteAsync(Guid userId, string email, string canonicalName, CancellationToken cancellationToken);
}
