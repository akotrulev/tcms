using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work.Home;

/// <summary>
/// Writes the one digest a project keeps (spec 049). Only the product's own AI writes it: the server agent's credential or
/// the in-app assistant's, and the credential says who paid and who wrote.
/// </summary>
internal sealed class DigestService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    ITokenContext token,
    IIdGenerator ids,
    TimeProvider time)
{
    public const string Permission = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Replaces the project's digest.</summary>
    /// <remarks>
    /// The credential is asked first, so a caller that may never write one is told that, whatever it may do on the project.
    /// </remarks>
    public async Task<DigestOutcome> WriteAsync(
        Guid userId, Guid projectId, DigestBody? body, CancellationToken cancellationToken)
    {
        if (PayerOf(token.Token) is not { } payer)
        {
            return new DigestOutcome.NotAnAiCredential();
        }

        if (await scope.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return new DigestOutcome.NoProject();
        }

        if (!await access.CanDoAsync(userId, projectId, Permission, cancellationToken))
        {
            return new DigestOutcome.NotAllowed();
        }

        var now = time.GetUtcNow();
        if (!DigestRules.TryRead(body, now, out var digest, out var refused))
        {
            return new DigestOutcome.Refused(refused);
        }

        await StoreAsync(projectId, userId, payer, digest, now, cancellationToken);
        WorkTelemetry.DigestsWritten.Add(1, new KeyValuePair<string, object?>(WorkTelemetry.PayerTag, payer.ToString()));
        var named = await people.ResolveAsync(CompanyId, [userId], cancellationToken);
        return new DigestOutcome.Written(new Digest(
            digest.Body, payer, digest.PeriodFrom, digest.PeriodTo, projectId, project.Key, now,
            named.GetValueOrDefault(userId)));
    }

    /// <summary>Who pays for what this credential writes; null for a credential that writes no digest.</summary>
    private static DigestPayer? PayerOf(ApiTokenPrincipal? credential) => credential?.Purpose switch
    {
        ApiTokenPurpose.ServerAgent => DigestPayer.SERVER_AGENT,
        ApiTokenPurpose.InAppAssistant => DigestPayer.PERSON,
        _ => null,
    };

    /// <summary>One statement, so two writes of a project's first digest both land instead of one failing on the key.</summary>
    private async Task StoreAsync(
        Guid projectId, Guid userId, DigestPayer payer, DigestText digest, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO project_digest
                   (id, company_id, project_id, body, period_from, period_to, payer, written_at, written_by)
            VALUES ({ids.NewId()}, {CompanyId}, {projectId}, {digest.Body}, {digest.PeriodFrom}, {digest.PeriodTo},
                    {payer.ToString()}, {now}, {userId})
            ON CONFLICT (company_id, project_id) DO UPDATE
               SET body = EXCLUDED.body, period_from = EXCLUDED.period_from, period_to = EXCLUDED.period_to,
                   payer = EXCLUDED.payer, written_at = EXCLUDED.written_at, written_by = EXCLUDED.written_by
            """,
            cancellationToken);
}
