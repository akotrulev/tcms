using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ConditionEntity = Tcms.Repository.Persistence.Condition;
using ConditionView = Tcms.Http.Contract.Condition;

namespace Tcms.Repository.Conditions;

/// <summary>
/// One project's reusable condition library — the read, and the two writers (the Java <c>ConditionService</c>). The gate is
/// <see cref="ProjectScope"/>, so a caller passes exactly the two gates <c>GET /projects/{projectId}</c> applies: the project in their company
/// first, then the explicit grant. A library describes how the client's system is operated, so it is behind the grant and not merely behind the company.
/// </summary>
/// <remarks>
/// <para>
/// An edit propagates to every case and suite attaching the entry, because an attachment is a reference and not a copy. There is no fork
/// on edit and no confirmation round-trip here: the impact warning is the client's, computed from the honest counts served below. The order
/// of the checks is permission, then existence, then <c>If-Match</c>, then validation, so a viewer is refused before learning whether an id
/// exists and a stale precondition is reported before a body is judged against a version somebody has moved on from.
/// </para>
/// <para>No <c>Idempotency-Key</c> and no uniqueness check on the title: a duplicate is visible in the picker next to its twin the moment the create returns.</para>
/// </remarks>
internal sealed class ConditionService(
    TcmsDbContext db,
    ProjectScope scope,
    ConditionLibrary library,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IConditionService
{
    /// <summary>Roles spec, Repository table: Test Engineer and above; not Viewer, not Automation Service.</summary>
    private const string ManageLibrary = "library:manage";

    private const string AuditTarget = "condition";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// The project's matching live entries most-used first, or null when the caller may not see the project. Null and an empty list are
    /// different answers: 404 for "you may not see this project", <c>[]</c> for "you may, and nothing matched", which a user who cannot load the
    /// dialog could not clear.
    /// </summary>
    public async Task<IReadOnlyList<ConditionView>?> FindLibraryAsync(
        Guid userId, Guid projectId, ConditionQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            ? await RankAsync(await library.FindLibraryAsync(projectId, query.Types, query.Needle, cancellationToken), cancellationToken)
            : null;
    }

    /// <summary>
    /// Two count queries for the page, then a sort by the <em>case</em> count: the two numbers are about different things, so a blended key would
    /// be an ordering by a quantity that does not exist. The case count is the one an author is choosing between entries on. Ties are by title, then id.
    /// </summary>
    private async Task<IReadOnlyList<ConditionView>> RankAsync(IReadOnlyList<ConditionEntity> live, CancellationToken cancellationToken)
    {
        if (live.Count == 0)
        {
            return [];
        }

        var (cases, suites) = await library.UsageOfAsync([.. live.Select(condition => condition.Id)], cancellationToken);
        return [.. live
            .Select(condition => ViewOf(condition, cases.GetValueOrDefault(condition.Id), suites.GetValueOrDefault(condition.Id)))
            .OrderByDescending(view => view.UsageCount)
            .ThenBy(view => view.Title, StringComparer.Ordinal)
            .ThenBy(view => view.Id.ToString("D"), StringComparer.Ordinal)];
    }

    public async Task<ConditionWrite> CreateAsync(Guid userId, Guid projectId, ConditionBody request, CancellationToken cancellationToken)
    {
        switch (await scope.WriteGateAsync(userId, projectId, ManageLibrary, cancellationToken))
        {
            case ProjectScope.Gate.Unreachable:
                return new ConditionWrite.NotFound();
            case ProjectScope.Gate.Denied:
                return new ConditionWrite.Forbidden();
        }

        var validated = ConditionEdit.Validate(request);
        if (validated is ConditionEdit.Outcome.Invalid invalid)
        {
            return new ConditionWrite.Invalid(invalid.Errors);
        }

        var edit = ((ConditionEdit.Outcome.Valid)validated).Edit;

        var now = time.GetUtcNow();
        var created = ConditionEntity.Create(ids.NewId(), CompanyId, projectId, edit, userId, now);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(created);
        db.Add(Audit(projectId, userId, "condition.created", created, now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Zero by construction on both counts: nothing can attach an entry created in this transaction.
        return new ConditionWrite.Created(ViewOf(created, 0, 0));
    }

    /// <param name="expectedVersion">The <c>If-Match</c> the client sent, or null for last-write-wins — right for a caller with no prior read.</param>
    public async Task<ConditionWrite> UpdateAsync(
        Guid userId, Guid projectId, Guid conditionId, long? expectedVersion, ConditionBody request, CancellationToken cancellationToken)
    {
        switch (await scope.WriteGateAsync(userId, projectId, ManageLibrary, cancellationToken))
        {
            case ProjectScope.Gate.Unreachable:
                return new ConditionWrite.NotFound();
            case ProjectScope.Gate.Denied:
                return new ConditionWrite.Forbidden();
        }

        if (await library.FindLiveInProjectAsync(projectId, conditionId, cancellationToken) is not { } condition)
        {
            return new ConditionWrite.NotFound();
        }

        // Checked here as well as by the lock_version token, and the two are not redundant: this one reports the stale read the client can act
        // on before anything is written; the token is the backstop for a commit that lands between the read above and the save below.
        if (expectedVersion is { } expected && expected != condition.LockVersion)
        {
            return new ConditionWrite.Stale();
        }

        var validated = ConditionEdit.Validate(request);
        if (validated is ConditionEdit.Outcome.Invalid invalid)
        {
            return new ConditionWrite.Invalid(invalid.Errors);
        }

        var edit = ((ConditionEdit.Outcome.Valid)validated).Edit;

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        condition.ApplyEdit(edit, userId, now);
        db.Add(Audit(projectId, userId, "condition.updated", condition, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The backstop firing: the same answer as the explicit check, because the caller's remedy is identical.
            return new ConditionWrite.Stale();
        }

        await transaction.CommitAsync(cancellationToken);

        // Re-counted rather than assumed: the client renders these as the impact of the NEXT edit.
        var (cases, suites) = await library.UsageOfAsync([condition.Id], cancellationToken);
        return new ConditionWrite.Updated(ViewOf(condition, cases.GetValueOrDefault(condition.Id), suites.GetValueOrDefault(condition.Id)));
    }

    /// <summary>
    /// A library entry the <c>.feature</c> import owns — the Java package-private <c>createImported</c>: gateless, because the import has already
    /// asked <c>library:manage</c> once for the request, and it joins the import's transaction (<see cref="WriteTransaction"/>). Saved at once so
    /// the rows that attach it by id can see it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The title and body failed <see cref="ConditionEdit"/>: the import's truncation rule and the validator have drifted apart, a defect and not a row to report.</exception>
    internal async Task<ConditionEntity> CreateImportedAsync(
        Guid userId, Guid projectId, string title, IReadOnlyList<string> body, string importedKey, CancellationToken cancellationToken)
    {
        if (ConditionEdit.Validate(new ConditionBody(title, nameof(ConditionType.PRE), [.. body])) is not ConditionEdit.Outcome.Valid valid)
        {
            throw new InvalidOperationException("An imported Background step failed condition validation.");
        }

        var now = time.GetUtcNow();
        var created = ConditionEntity.CreateImported(ids.NewId(), CompanyId, projectId, valid.Edit, importedKey, userId, now);
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        db.Add(created);
        db.Add(Audit(projectId, userId, "condition.created", created, now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return created;
    }

    /// <summary>
    /// Re-titles an import-owned entry whose step text was truncated differently than before. The <c>imported_key</c> hashes the step's BODY, so
    /// the body of an entry the import owns can never have moved; the title is the truncation of the step text and the budget is a constant somebody
    /// may one day raise. Does nothing when the row was retired since the plan read it: an import must not resurrect what a human retired.
    /// </summary>
    internal async Task RetitleImportedAsync(Guid userId, Guid projectId, Guid conditionId, string title, CancellationToken cancellationToken)
    {
        if (await library.FindLiveInProjectAsync(projectId, conditionId, cancellationToken) is not { } condition)
        {
            return;
        }

        var now = time.GetUtcNow();
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        condition.ApplyEdit(new ConditionEdit(title, ConditionEdit.ParseType(condition.Type)!.Value, JsonSerializer.Deserialize<string[]>(condition.Body) ?? []), userId, now);
        db.Add(Audit(projectId, userId, "condition.updated", condition, now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    internal static ConditionView ViewOf(ConditionEntity condition, int cases, int suites) =>
        new(
            body: JsonSerializer.Deserialize<string[]>(condition.Body) ?? [],
            id: condition.Id,
            lockVersion: condition.LockVersion,
            suiteUsageCount: suites,
            title: condition.Title,
            type: ConditionEdit.ParseType(condition.Type) ?? throw new InvalidOperationException($"Stored condition type '{condition.Type}' is not PRE, POST or BOTH."),
            usageCount: cases);

    /// <summary>The title, because it is what an audit reader recognises the entry by and the one thing the id does not tell them.</summary>
    private AuditEventEntity Audit(Guid projectId, Guid userId, string action, ConditionEntity condition, DateTimeOffset now) =>
        AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, action, AuditTarget, [condition.Id],
            new JsonObject { ["title"] = condition.Title }.ToJsonString(), now);
}
