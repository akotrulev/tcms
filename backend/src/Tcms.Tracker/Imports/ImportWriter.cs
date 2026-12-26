using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using ImportDroppedFieldRow = Tcms.Tracker.Persistence.ImportDroppedField;
using ImportRunRow = Tcms.Tracker.Persistence.ImportRun;
using IssueCommentRow = Tcms.Tracker.Persistence.IssueComment;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The Java <c>ImportWriter</c>: the source read whole with no transaction open, then one write transaction, all of it or
/// none. A batched write would leave part of a project behind, with no way to tell which part. It creates no status or type:
/// an import may not reconfigure a project.
/// </summary>
internal sealed class ImportWriter(
    TcmsDbContext db,
    ImportSources sources,
    IProjectKeys keys,
    LabelService labels,
    ReleaseService releases,
    ICompanyMembershipRepository memberships,
    IProjectAccess access,
    IOutbox outbox,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time)
{
    /// <summary><c>V5</c>'s <c>issue_rank_default</c> spacing.</summary>
    private const decimal RankSpacing = 1024;

    private const string Collided =
        "The source's issue keys are no longer free in this company — they were when the preview ran. Imported issues keep "
        + "their original key, so the import cannot create a second one. Nothing was written; the project is unchanged.";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// One accepted run, in the company scope the caller opened. A refused site gets the unexplained sentence: its own message
    /// names the host, which neither the report nor a log carries.
    /// </summary>
    /// <returns>A failed result for what can be said to a person; anything else is thrown.</returns>
    public async Task<ImportResult> RunAsync(ImportDispatch dispatch, CancellationToken cancellationToken)
    {
        var confirmed = dispatch.Confirmed;
        try
        {
            var snapshot = await sources.CallAsync(
                confirmed.Connection,
                source => source.SnapshotAsync(
                    confirmed.Connection, confirmed.SourceProjectKey, static _ => { }, cancellationToken),
                cancellationToken);
            return await WriteAsync(dispatch, snapshot, cancellationToken);
        }
        catch (ImportSourceUnavailableException unavailable)
        {
            return ImportResult.Failed($"{unavailable.Message} {ImportResult.Unchanged}");
        }
        catch (ImportUrlRefusedException)
        {
            return ImportResult.Failed(ImportResult.Unexplained);
        }
    }

    private async Task<ImportResult> WriteAsync(
        ImportDispatch dispatch, SourceProjectSnapshot snapshot, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await KeysTakenAsync(snapshot, cancellationToken))
        {
            return ImportResult.Failed(Collided);
        }

        var targets = await TargetsAsync(dispatch, cancellationToken);
        if (snapshot.Issues.FirstOrDefault(issue => !targets.ContainsKey(ImportNames.Key(issue.StatusName))) is { } unmapped)
        {
            return ImportResult.Failed(
                $"The source project uses a status this import was not asked about: \"{unmapped.StatusName}\". "
                + $"{ImportResult.Unchanged} Run the preview again and map it.");
        }

        var written = await AddAllAsync(dispatch, snapshot, targets, cancellationToken);
        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ImportResult.Written(written);
    }

    /// <summary>
    /// Releases, labels, issues with their comments and labels, then the run and its dropped fields, all added to one unit of
    /// work. One key allocation for the whole run: its row lock is held until the issues using the numbers commit.
    /// </summary>
    private async Task<int> AddAllAsync(
        ImportDispatch dispatch,
        SourceProjectSnapshot snapshot,
        IReadOnlyDictionary<string, IssueStatusRow> targets,
        CancellationToken cancellationToken)
    {
        var projectId = dispatch.ProjectId;
        var options = dispatch.Confirmed.Options;
        var now = time.GetUtcNow();
        var types = await TypesAsync(snapshot, projectId, cancellationToken);
        var ordered = ImportWriteRules.InParentOrder(snapshot.Issues, types);
        var allocation = await keys.AllocateAsync(projectId, Math.Max(1, ordered.Count), cancellationToken);
        var imported = await releases.ImportReleasesAsync(projectId, snapshot.Versions, dispatch.ActorId, cancellationToken);
        var releaseIds = imported.ReleaseIds;
        var labelIds = await LabelsAsync(dispatch, snapshot, now, cancellationToken);
        var people = await PeopleAsync(snapshot, cancellationToken);
        var assignable = await AssignableAsync(ordered, people, projectId, cancellationToken);
        decimal? firstRank = options.PreserveBacklogOrder ? await NextRankAsync(projectId, cancellationToken) : null;

        var idsBySourceKey = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var issuesByStatus = new Dictionary<Guid, int>();
        var comments = 0;
        for (var index = 0; index < ordered.Count; index++)
        {
            var source = ordered[index];
            var target = targets[ImportNames.Key(source.StatusName)];
            var type = types.GetValueOrDefault(ImportNames.Key(source.TypeName))
                ?? throw new InvalidOperationException("The source listed no type for one of its issues.");
            var assignee = ImportWriteRules.UserOf(source.AssigneeEmail, people);
            var releaseId = ImportWriteRules.FirstRelease(source, releaseIds);
            var issue = IssueRow.Imported(
                ids.NewId(), CompanyId, projectId, source.Key, allocation.SeqAt(index), type.Id, target.Id,
                ImportWriteRules.ParentOf(source, idsBySourceKey), source.Title, source.Description,
                releaseId is null ? null : imported.StackId,
                releaseId,
                assignee is { } user && assignable.Contains(user) ? user : null,
                ImportWriteRules.UserOf(source.ReporterEmail, people), dispatch.ActorId, source.CreatedAt ?? now,
                firstRank + (RankSpacing * index), now);
            db.Add(issue);
            idsBySourceKey[source.Key] = issue.Id;
            issuesByStatus[target.Id] = issuesByStatus.GetValueOrDefault(target.Id) + 1;
            comments += AddComments(issue.Id, source, people, now);
            foreach (var labelId in ImportWriteRules.LabelIds(source, options.LabelPerSprint, labelIds))
            {
                labels.ImportAssignment(issue.Id, labelId, now);
            }
        }

        var dropped = DroppedFields.Of(snapshot, options.LabelPerSprint);
        db.AddRange(dropped.Select((field, position) =>
            ImportDroppedFieldRow.Of(ids.NewId(), CompanyId, dispatch.RunId, field, position)));
        var run = await db.Set<ImportRunRow>().SingleAsync(row => row.Id == dispatch.RunId, cancellationToken);
        run.Complete(
            new ImportCounts(ordered.Count, releaseIds.Count, comments, labelIds.Count, dropped.Sum(field => field.ValueCount)),
            ImportReportColumns.ToJson(ImportWriteRules.Applied(dispatch.Confirmed.Mapping, targets, issuesByStatus)),
            ImportReportColumns.ToJson<ImportedPerson>([.. people.Values]),
            time.GetUtcNow());
        return ordered.Count;
    }

    /// <summary>
    /// The preview's collision blocker, asked again: the company can have gained a key since. Refused here rather than by
    /// <c>uq_issue_key</c>, whose message names an index.
    /// </summary>
    private async Task<bool> KeysTakenAsync(SourceProjectSnapshot snapshot, CancellationToken cancellationToken)
    {
        var sourceKeys = snapshot.Issues.Select(issue => issue.Key).ToList();
        return sourceKeys.Count > 0 && (await db.ExistingKeysAsync(sourceKeys, cancellationToken)).Count > 0;
    }

    /// <summary>The project's status each mapped source status goes to.</summary>
    private async Task<IReadOnlyDictionary<string, IssueStatusRow>> TargetsAsync(
        ImportDispatch dispatch, CancellationToken cancellationToken)
    {
        var statuses = await db.Set<IssueStatusRow>().AsNoTracking()
            .Where(status => status.ProjectId == dispatch.ProjectId)
            .ToDictionaryAsync(status => status.Id, cancellationToken);
        var targets = new Dictionary<string, IssueStatusRow>(ImportNames.Comparer);
        foreach (var entry in dispatch.Confirmed.Mapping)
        {
            if (entry.TargetStatusId is { } id && statuses.TryGetValue(id, out var status))
            {
                targets[ImportNames.Key(entry.SourceStatusName)] = status;
            }
        }

        return targets;
    }

    /// <summary>Each source type on the project type the preview showed for it.</summary>
    private async Task<IReadOnlyDictionary<string, IssueTypeEntity>> TypesAsync(
        SourceProjectSnapshot snapshot, Guid projectId, CancellationToken cancellationToken)
    {
        var projectTypes = await db.Set<IssueTypeEntity>().AsNoTracking()
            .Where(type => type.ProjectId == projectId)
            .OrderBy(type => type.Position).ThenBy(type => type.Id)
            .ToListAsync(cancellationToken);
        var matched = new Dictionary<string, IssueTypeEntity>(ImportNames.Comparer);
        foreach (var type in snapshot.Types)
        {
            matched[ImportNames.Key(type.Name)] = ImportPreviewRules.MatchType(type, projectTypes);
        }

        return matched;
    }

    private async Task<IReadOnlyDictionary<string, Guid>> LabelsAsync(
        ImportDispatch dispatch, SourceProjectSnapshot snapshot, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var names = snapshot.Issues
            .SelectMany(issue => ImportWriteRules.LabelNames(issue, dispatch.Confirmed.Options.LabelPerSprint))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return names.Count == 0
            ? new Dictionary<string, Guid>()
            : await labels.ImportLabelsAsync(dispatch.ProjectId, names, dispatch.ActorId, now, cancellationToken);
    }

    private async Task<OrderedDictionary<string, ImportedPerson>> PeopleAsync(
        SourceProjectSnapshot snapshot, CancellationToken cancellationToken)
    {
        var emails = snapshot.People.Select(person => ImportNames.Key(person.Email))
            .Where(email => email.Length > 0)
            .Distinct(ImportNames.Comparer)
            .ToList();
        var members = emails.Count == 0
            ? []
            : await memberships.FindByEmailsAsync(CompanyId, emails, cancellationToken);
        return ImportWriteRules.People(snapshot.People, members);
    }

    /// <summary>
    /// Who among the matched assignees may be handed work here: an active member who can open the project. Anyone else is
    /// left unassigned rather than refused: one person without a grant may not fail a whole migration.
    /// </summary>
    private async Task<IReadOnlySet<Guid>> AssignableAsync(
        IReadOnlyList<SourceIssue> issues,
        IReadOnlyDictionary<string, ImportedPerson> people,
        Guid projectId,
        CancellationToken cancellationToken)
    {
        var matched = issues.Select(issue => ImportWriteRules.UserOf(issue.AssigneeEmail, people)).OfType<Guid>().Distinct();
        var viewers = await access.UsersWhoCanDoAsync(
            [.. matched], projectId, IProjectAccess.ViewProject, cancellationToken);
        var assignable = new HashSet<Guid>();
        foreach (var userId in viewers)
        {
            if (await memberships.IsActiveMemberAsync(CompanyId, userId, cancellationToken))
            {
                assignable.Add(userId);
            }
        }

        return assignable;
    }

    /// <summary>
    /// The rank the next insert into this project would take, <c>tcms_issue_rank_default</c>'s own predicate (deleted issues
    /// included), so an imported backlog does not interleave with what was there.
    /// backend/src/main/java/com/tcms/tracker/imports/ImportWriter.java:619
    /// </summary>
    private Task<decimal> NextRankAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        return db.Database.SqlQuery<decimal>($"""
            SELECT coalesce(max(i.rank), 0) + 1024 AS "Value" FROM issue i
             WHERE i.company_id = CAST({companyId} AS uuid)
               AND i.project_id = CAST({projectId} AS uuid)
            """).SingleAsync(cancellationToken);
    }

    private int AddComments(
        Guid issueId, SourceIssue source, IReadOnlyDictionary<string, ImportedPerson> people, DateTimeOffset now)
    {
        foreach (var comment in source.Comments)
        {
            db.Add(IssueCommentRow.Imported(
                ids.NewId(), CompanyId, issueId, comment.Body, ImportWriteRules.UserOf(comment.AuthorEmail, people),
                comment.AuthorName, comment.CreatedAt ?? now));
        }

        return source.Comments.Count;
    }
}
