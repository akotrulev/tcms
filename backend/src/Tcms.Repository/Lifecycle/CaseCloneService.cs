using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Storage;
using Tcms.Storage.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AttachmentEntity = Tcms.Storage.Persistence.Attachment;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using CaseView = Tcms.Http.Contract.TestCase;
using StepRow = Tcms.Repository.Persistence.TestStep;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Lifecycle;

/// <summary>
/// Cloning a case (the Java <c>CaseCloneService</c>): the create path with a body derived from the source, so a copy is as valid as anything a
/// person could have typed and six of the clone rules hold by construction — a newly allocated key, a <c>DRAFT</c> status, version 1 written by the
/// create, no shared history, no execution history, and an <c>Idempotency-Key</c> that behaves exactly as it does on a create.
/// </summary>
/// <remarks>
/// <para>
/// The gate is <c>case:create</c> and the source is read through the project's visibility, so an unreachable project or a case that is not in it
/// is a bodiless 404 and the 403 is reached only after the caller has been shown the case.
/// </para>
/// <para>
/// What is stripped: the automation key, and with it <c>AUTOMATED</c> (a case claiming automation with no key can be matched by no CI result, and
/// relaxing the validator would be the wrong fix); step ids, so the source's results stay on the source; the change comment, which is hashed; and
/// the owner. Condition declines come along only when the copy lands in the source's own suite.
/// </para>
/// <para>
/// Attachments are byte-copied, not shared by reference: two rows over one storage key mean deleting either destroys the other's bytes. The rows
/// and the audit row commit together and the bytes are copied last, so the failure left behind is a row whose file is missing, which is findable,
/// never a file no row names. A source row whose bytes are already gone is skipped. The create commits first on its own transaction (plan 027 D26).
/// </para>
/// </remarks>
internal sealed class CaseCloneService(
    TcmsDbContext db,
    ProjectScope scope,
    CaseCreateService creation,
    CaseConditions conditions,
    IAttachmentStore store,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string AuditAction = "case.cloned";
    private const string AuditTarget = "test_case";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<CaseWrite> CloneAsync(
        Guid userId, Guid projectId, Guid caseId, CloneBody request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } source)
        {
            return new CaseWrite.NotFound();
        }

        var created = await creation.CreateAsync(userId, projectId, await DeriveAsync(source, request, cancellationToken), idempotencyKey, cancellationToken);
        if (created is CaseWrite.Created fresh)
        {
            var now = time.GetUtcNow();
            var copies = await RecordCopiesAsync(userId, projectId, source, fresh.View, now, cancellationToken);
            foreach (var (from, to) in copies)
            {
                store.Copy(from, to);
            }
        }

        return created;
    }

    private async Task<CaseRequest> DeriveAsync(TestCaseRow source, CloneBody request, CancellationToken cancellationToken)
    {
        var steps = await db.Set<StepRow>().AsNoTracking().Where(step => step.CaseId == source.Id).OrderBy(step => step.Position).ToListAsync(cancellationToken);
        var classificationValues = await db.Set<CaseClassification>().AsNoTracking()
            .Where(value => value.CaseId == source.Id).Select(value => value.ValueId).ToListAsync(cancellationToken);
        var attached = await db.Set<CaseCondition>().AsNoTracking().Where(row => row.CaseId == source.Id).OrderBy(row => row.Position).ToListAsync(cancellationToken);
        var tags = await db.Set<CaseTag>().AsNoTracking().Where(row => row.CaseId == source.Id).Select(row => row.Tag).OrderBy(tag => tag).ToListAsync(cancellationToken);

        var targetSuite = request.SuiteId ?? source.SuiteId;
        var declines = targetSuite == source.SuiteId
            ? await conditions.DeclinedAtSuiteAsync(source.Id, source.SuiteId, cancellationToken)
            : [];
        var stored = CaseEdit.AsRequest(source, steps);
        return stored with
        {
            Title = request.Title,
            SuiteId = targetSuite,
            AutomationStatus = ClonedAutomationStatus(stored.AutomationStatus),
            AutomationKey = null,
            Steps = [.. stored.Steps!.Select(step => step! with { Id = null })],
            ClassificationValueIds = [.. classificationValues.Select(value => (Guid?)value)],
            Tags = [.. tags],
            Preconditions = [.. attached.Where(row => row.Kind == SuiteCondition.Pre).Select(row => new ConditionRefBody(row.ConditionId, null))],
            Postconditions = [.. attached.Where(row => row.Kind != SuiteCondition.Pre).Select(row => new ConditionRefBody(row.ConditionId, null))],
            DeclinedConditionIds = [.. declines.Select(id => (Guid?)id)],
        };
    }

    /// <summary>
    /// <c>AUTOMATED</c> becomes <c>TO_BE_AUTOMATED</c> and every other status is copied. The two clone rules "copy the status" and "never copy the
    /// key" cannot both hold for the one status where either matters, since the validator refuses <c>AUTOMATED</c> with no key; the copy
    /// genuinely is meant to be automated and has no automation yet, which is what the target value says.
    /// </summary>
    private static AutomationStatus? ClonedAutomationStatus(AutomationStatus? source) =>
        source == AutomationStatus.AUTOMATED ? AutomationStatus.TO_BE_AUTOMATED : source;

    private async Task<IReadOnlyList<(string From, string To)>> RecordCopiesAsync(
        Guid userId, Guid projectId, TestCaseRow source, CaseView clone, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var files = await db.Set<AttachmentEntity>().AsNoTracking().OwnedBy(AttachmentOwner.Case, [source.Id]).ToListAsync(cancellationToken);
        var copies = new List<(string, string)>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var file in files.Where(file => store.Exists(file.StorageKey)))
        {
            var key = BlobUpload.Key(CompanyId, clone.Id, ids);
            db.Add(AttachmentEntity.CopyForCase(ids.NewId(), file, clone.Id, key, userId, now));
            copies.Add((file.StorageKey, key));
        }

        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, AuditAction, AuditTarget, [clone.Id],
            new JsonObject { ["key"] = clone.Key, ["clonedFrom"] = source.Key, ["clonedFromId"] = source.Id.ToString() }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return copies;
    }
}
