using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using SuiteEntity = Tcms.Repository.Persistence.Suite;
using ConditionEntity = Tcms.Repository.Persistence.Condition;
using SuiteView = Tcms.Http.Contract.Suite;

namespace Tcms.Repository.Suites;

/// <summary>
/// One project's suite tree, as the flat list the contract specifies — the Java <c>SuiteService</c>. Flat is the data since
/// §98, not a serialization choice. Every read is the project read gate first (company, then the explicit grant), borrowed
/// from <see cref="ProjectScope"/> and never restated.
/// </summary>
/// <remarks>
/// A handful of queries, never one per suite: the suites, their member counts, their condition attachments, tag rules and
/// added cases, grouped in memory. The write services serve the suite they wrote back through <see cref="ViewOfAsync"/>, so a
/// field cannot read one way on create and another on the reload that follows.
/// </remarks>
internal sealed class SuiteService(
    TcmsDbContext db, ProjectScope scope, SuiteMembership membership, ConditionLibrary library, ICompanyContext company)
{
    /// <summary>The project's live suites; null (a 404) when the caller may not see the project, <c>[]</c> when it has none.</summary>
    public async Task<IReadOnlyList<SuiteView>?> FindTreeAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            ? await RenderAsync(projectId, cancellationToken)
            : null;

    /// <summary>
    /// One suite, or null when the caller may not see the project <em>or</em> the suite is not in it: an id that answered
    /// differently for "no such suite" and "not your suite" would be an oracle.
    /// </summary>
    public async Task<SuiteView?> FindOneAsync(Guid userId, Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        await FindTreeAsync(userId, projectId, cancellationToken) is { } tree
            ? tree.FirstOrDefault(suite => suite.Id == suiteId)
            : null;

    /// <summary>One written suite, as the API serves it. Ungated: the caller has already passed a gate for <paramref name="projectId"/>.</summary>
    public async Task<SuiteView> ViewOfAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        (await RenderAsync(projectId, cancellationToken)).FirstOrDefault(suite => suite.Id == suiteId)
        ?? throw new InvalidOperationException($"Suite {suiteId} was written and did not read back.");

    private async Task<IReadOnlyList<SuiteView>> RenderAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        var live = await db.Set<SuiteEntity>().AsNoTracking()
            .Where(suite => suite.ProjectId == projectId && suite.DeletedAt == null)
            .OrderBy(suite => suite.KeySeq).ThenBy(suite => suite.Id)
            .ToListAsync(cancellationToken);
        if (live.Count == 0)
        {
            return [];
        }

        var suiteIds = live.Select(suite => suite.Id).ToArray();
        var counts = await membership.CountsBySuiteAsync(companyId, projectId, cancellationToken);
        var arms = await membership.ArmsBySuiteAsync(companyId, projectId, cancellationToken);
        var conditions = await ConditionsBySuiteAsync(suiteIds, cancellationToken);
        var tagRules = (await db.Set<SuiteTagRule>().AsNoTracking()
                .Where(rule => suiteIds.Contains(rule.SuiteId))
                .OrderBy(rule => rule.Tag)
                .ToListAsync(cancellationToken))
            .ToLookup(rule => rule.SuiteId, rule => rule.Tag);
        var added = (await db.Set<SuiteCase>().AsNoTracking()
                .Where(member => suiteIds.Contains(member.SuiteId))
                .OrderBy(member => member.CaseId)
                .ToListAsync(cancellationToken))
            .ToLookup(member => member.SuiteId, member => member.CaseId);

        return [.. live.Select(suite =>
        {
            var suiteArms = arms.GetValueOrDefault(suite.Id, SuiteMembership.Arms.None);
            var addedIds = added[suite.Id].ToList();
            return new SuiteView(
                addedCount: addedIds.Count,
                caseCount: (int)counts.GetValueOrDefault(suite.Id),
                caseIds: addedIds,
                description: suite.Description,
                filedCount: (int)suiteArms.Filed,
                id: suite.Id,
                key: suite.Key,
                lifecycleStatus: ContractEnum.Parse<LifecycleStatus>(suite.LifecycleStatus),
                lockVersion: (int)suite.LockVersion,
                name: suite.Name,
                postconditions: conditions.GetValueOrDefault((suite.Id, SuiteCondition.Post), []),
                preconditions: conditions.GetValueOrDefault((suite.Id, SuiteCondition.Pre), []),
                taggedCount: (int)suiteArms.Tagged,
                tagRules: [.. tagRules[suite.Id]]);
        })];
    }

    /// <summary>
    /// Each attachment resolved against the live library and grouped by suite and kind, in the stored order (a condition list is a
    /// sequence of actions). An attachment whose entry was retired is left out: serving it would offer a withdrawn precondition as
    /// current.
    /// </summary>
    private async Task<Dictionary<(Guid SuiteId, string Kind), IReadOnlyList<CaseConditionRef>>> ConditionsBySuiteAsync(
        Guid[] suiteIds, CancellationToken cancellationToken)
    {
        var attachments = await SuiteConditionQueries.LibraryAttachments(db, suiteIds).AsNoTracking().ToListAsync(cancellationToken);
        if (attachments.Count == 0)
        {
            return [];
        }

        var entries = await library.LiveByIdsAsync([.. attachments.Select(row => row.ConditionId!.Value).Distinct()], cancellationToken);
        var attachmentIds = attachments.Select(row => row.Id).ToArray();
        var declines = (await db.Set<CaseConditionOptout>().AsNoTracking()
                .Where(optout => attachmentIds.Contains(optout.SuiteConditionId))
                .GroupBy(optout => optout.SuiteConditionId)
                .Select(group => new { group.Key, Count = group.LongCount() })
                .ToListAsync(cancellationToken))
            .ToDictionary(row => row.Key, row => row.Count);

        return attachments
            .Where(row => entries.ContainsKey(row.ConditionId!.Value))
            .GroupBy(row => (row.SuiteId, row.Kind))
            .ToDictionary(
                group => group.Key,
                IReadOnlyList<CaseConditionRef> (group) =>
                [
                    .. group.Select(row => RefOf(row, entries[row.ConditionId!.Value], declines.GetValueOrDefault(row.Id))),
                ]);
    }

    private static CaseConditionRef RefOf(SuiteCondition attachment, ConditionEntity entry, long declines) =>
        new(
            body: JsonSerializer.Deserialize<string[]>(entry.Body) ?? [],
            conditionId: entry.Id,
            declineCount: declines,
            id: attachment.Id,
            inherited: false,
            inheritedFrom: null,
            inline: false,
            position: attachment.Position,
            title: entry.Title);
}
