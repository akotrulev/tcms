using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads seeded audit events through the host's <see cref="TcmsDbContext"/>, as module code will: by the
/// scope's company filter and the database's policy together, or with the filter lifted so only RLS decides.
/// Each read is limited to the ids a test seeded, so no test sees another's rows.
/// </summary>
public static class AuditEventReader
{
    /// <summary>The markers of the events in <paramref name="ids"/> this scope can see, in order.</summary>
    public static Task<List<string?>> MarkersAsync(TcmsDbContext db, IReadOnlyCollection<Guid> ids) =>
        db.Set<AuditEvent>()
            .Where(audit => ids.Contains(audit.Id))
            .OrderBy(audit => audit.RequestId)
            .Select(audit => audit.RequestId)
            .ToListAsync();

    /// <summary>As <see cref="MarkersAsync"/> with the company filter lifted: what RLS alone lets through.</summary>
    public static Task<List<string?>> MarkersPastTheFilterAsync(TcmsDbContext db, IReadOnlyCollection<Guid> ids) =>
        db.Set<AuditEvent>()
            .IgnoreQueryFilters([TcmsDbContext.CompanyFilterName])
            .Where(audit => ids.Contains(audit.Id))
            .OrderBy(audit => audit.RequestId)
            .Select(audit => audit.RequestId)
            .ToListAsync();

    /// <summary>Opens the context's connection — through the company interceptor — and reads its session.</summary>
    public static async Task<ConnectionSession> SessionAsync(TcmsDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        await db.Database.OpenConnectionAsync();
        var session = await TenancyProbe.SessionAsync(db.Database.GetDbConnection(), CancellationToken.None);
        await db.Database.CloseConnectionAsync();
        return session;
    }
}
