using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Lifecycle;

/// <summary>
/// The case editor's autosave buffer: <c>test_case_draft</c>'s writer (the Java <c>CaseDraftService</c>). One buffer per person per case, replaced
/// wholesale by each autosave.
/// </summary>
/// <remarks>
/// <para>
/// There is no promote operation and must not be: promotion would be a second write path into <c>test_case</c> whose input is by construction
/// unvalidated. The client restores the draft into the form and the user presses Save, which is the ordinary <c>PATCH</c>; the update service
/// clears the caller's draft once that save has validated.
/// </para>
/// <para>
/// The gate is <c>project:contribute</c> on all three verbs, the read included: a draft is somebody's unfinished sentence, shown nowhere else in the
/// product. Every verb goes through the live-case lookup, so a soft-deleted case answers 404 with its buffer still in the table.
/// </para>
/// </remarks>
internal sealed class CaseDraftService(
    TcmsDbContext db,
    ProjectScope scope,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private const string Contribute = "project:contribute";

    /// <summary>
    /// The ceiling on one buffered draft, serialized, in bytes: nothing else bounds a payload that is deliberately unvalidated, sent on a timer
    /// by a client, into a table nothing prunes. Bytes and not characters, so a case in a script that costs four per character gets the same
    /// room as one in ASCII.
    /// </summary>
    public const int MaxContentBytes = 256 * 1024;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<DraftWrite> SaveAsync(Guid userId, Guid projectId, Guid caseId, CaseDraftBody? body, CancellationToken cancellationToken) =>
        await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await BufferAsync(userId, projectId, caseId, body, cancellationToken),
            ProjectScope.Gate.Denied => new DraftWrite.Forbidden(),
            _ => new DraftWrite.NotFound(),
        };

    public async Task<DraftWrite> FindAsync(Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await ReadAsync(userId, projectId, caseId, cancellationToken),
            ProjectScope.Gate.Denied => new DraftWrite.Forbidden(),
            _ => new DraftWrite.NotFound(),
        };

    /// <summary>Discarding a draft that is not there succeeds: the caller asked for a state, and a second click or a retry must not read as an error.</summary>
    public async Task<DraftWrite> DiscardAsync(Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        switch (await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken))
        {
            case ProjectScope.Gate.Denied:
                return new DraftWrite.Forbidden();
            case ProjectScope.Gate.Unreachable:
                return new DraftWrite.NotFound();
        }

        if (await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is null)
        {
            return new DraftWrite.NotFound();
        }

        await db.Set<TestCaseDraft>().Where(draft => draft.CaseId == caseId && draft.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        return new DraftWrite.Discarded();
    }

    private async Task<DraftWrite> BufferAsync(Guid userId, Guid projectId, Guid caseId, CaseDraftBody? body, CancellationToken cancellationToken)
    {
        if (body?.LockVersion is null)
        {
            return new DraftWrite.Invalid(
                "lockVersion",
                "Send the lockVersion the editor is holding, so a restored draft can be recognised as written against an older version of the case.");
        }

        if (await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } testCase)
        {
            return new DraftWrite.NotFound();
        }

        var serialized = JsonSerializer.Serialize(body, TcmsJson.Options);
        if (Encoding.UTF8.GetByteCount(serialized) > MaxContentBytes)
        {
            return new DraftWrite.Invalid("content", "This draft is too large to buffer. Save the case to keep your work.");
        }

        var now = time.GetUtcNow();
        var existing = await db.Set<TestCaseDraft>().FirstOrDefaultAsync(draft => draft.CaseId == caseId && draft.UserId == userId, cancellationToken);
        var draft = existing ?? db.Add(TestCaseDraft.Buffer(caseId, userId, CompanyId, serialized, now)).Entity;
        if (existing is not null)
        {
            existing.Overwrite(serialized, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new DraftWrite.Found(Render(testCase, draft));
    }

    private async Task<DraftWrite> ReadAsync(Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        if (await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } testCase)
        {
            return new DraftWrite.NotFound();
        }

        var draft = await db.Set<TestCaseDraft>().AsNoTracking()
            .FirstOrDefaultAsync(row => row.CaseId == caseId && row.UserId == userId, cancellationToken);
        return draft is null ? new DraftWrite.Empty() : new DraftWrite.Found(Render(testCase, draft));
    }

    private static CaseDraftView Render(TestCase testCase, TestCaseDraft draft)
    {
        var stored = JsonNode.Parse(draft.Content) ?? throw new InvalidOperationException("A buffered draft could not be read back.");
        var lockVersion = (long?)stored["lockVersion"] ?? throw new InvalidOperationException("A buffered draft has no lockVersion.");
        return new CaseDraftView(lockVersion, lockVersion != testCase.LockVersion, Wire.Instant(draft.UpdatedAt), stored["content"]?.DeepClone());
    }
}
