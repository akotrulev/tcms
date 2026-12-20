using Microsoft.EntityFrameworkCore;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>The Java <c>AppUserRepository</c>: accounts, instance-wide (<c>app_user</c> has no company and no policy).</summary>
internal sealed class AppUserRepository(TcmsDbContext db, TimeProvider time) : IAppUserRepository
{
    public Task<AppUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Set<AppUser>().SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    /// <summary>
    /// Without case, as <c>citext</c> compares. The cast is kept from
    /// backend/src/main/java/com/tcms/identity/AppUserRepository.java:41: a <c>text</c> parameter would make
    /// Postgres compare as <c>text</c>, with case, and two casings of one address would read as two accounts.
    /// </summary>
    public Task<AppUser?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        db.Set<AppUser>()
            .FromSql($"SELECT * FROM app_user WHERE email = CAST({email} AS citext)")
            .SingleOrDefaultAsync(cancellationToken);

    public async Task InviteAsync(Guid userId, string email, string canonicalName, CancellationToken cancellationToken)
    {
        db.Set<AppUser>().Add(AppUser.Invite(userId, email, canonicalName, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
    }
}
