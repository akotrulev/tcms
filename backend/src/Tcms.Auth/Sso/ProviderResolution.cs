using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth.Sso;

/// <summary>
/// Which company a provider id belongs to, asked before any session or company exists — the Java
/// <c>ProviderResolution</c>, shared by the SSO and directory flows. The database function finds the company in
/// <c>identity_provider_lookup</c> and reads the provider inside it (SECURITY INVOKER: <c>identity_provider</c> is under
/// FORCE RLS, so a definer function would see nothing); the full configuration is read afterwards, inside the company, so
/// this never widens into an RLS bypass.
/// </summary>
internal static class ProviderResolution
{
    /// <summary>Run in an instance scope.</summary>
    public static async Task<ResolvedProvider?> ForProviderAsync(TcmsDbContext db, Guid providerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.Database.SqlQuery<ResolvedProvider>(
                $"""
                 SELECT company_id AS "CompanyId", issuer_uri AS "IssuerUri", client_id AS "ClientId", enabled AS "Enabled"
                   FROM tcms_resolve_identity_provider({providerId})
                 """)
            .ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }
}
