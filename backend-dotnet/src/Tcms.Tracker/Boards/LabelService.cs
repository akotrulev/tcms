using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueLabelRow = Tcms.Tracker.Persistence.IssueLabel;
using IssueLabelAssignmentRow = Tcms.Tracker.Persistence.IssueLabelAssignment;

namespace Tcms.Tracker.Boards;

/// <summary>
/// The Java <c>LabelService</c>: a project's labels and the set each issue carries. Configuring labels is
/// <c>board:configure</c>; putting one on an issue edits the issue, so it is <c>issue:edit</c>. Deleting a label takes it off
/// every issue (the database cascades). The importer's un-gated seam (<c>importLabels</c>) is B8's.
/// </summary>
internal sealed class LabelService(
    TcmsDbContext db, ProjectScope scope, ICompanyContext companyContext, TimeProvider time, IIdGenerator ids) : ILabelService
{
    private const string Configure = "board:configure";
    private const string EditIssue = "issue:edit";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<IReadOnlyList<Label>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.VisibleAsync(userId, projectId, cancellationToken) is { } project
            ? (await LabelsOfAsync(project.Id, cancellationToken)).Select(View).ToList()
            : null;

    public Task<TrackerGate<LabelOutcome>> CreateAsync(
        Guid userId, Guid projectId, LabelInput input, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Configure,
            project => ApplyCreateAsync(userId, project.Id, input, cancellationToken), cancellationToken);

    public Task<TrackerGate<LabelOutcome>> UpdateAsync(
        Guid userId, Guid labelId, LabelInput input, CancellationToken cancellationToken) =>
        OnLabelAsync(userId, labelId, label => ApplyUpdateAsync(label, input, cancellationToken), cancellationToken);

    public Task<TrackerGate<LabelOutcome>> DeleteAsync(Guid userId, Guid labelId, CancellationToken cancellationToken) =>
        OnLabelAsync(
            userId,
            labelId,
            async label =>
            {
                db.Remove(label);
                await db.SaveChangesAsync(cancellationToken);
                return new LabelOutcome.Deleted();
            },
            cancellationToken);

    public async Task<TrackerGate<LabelOutcome>> PutIssueLabelsAsync(
        Guid userId, string key, IssueLabelsInput input, CancellationToken cancellationToken) =>
        await db.LiveByKeyAsync(key, cancellationToken) is { } issue
            ? await scope.GatedAsync(
                userId, issue.ProjectId, EditIssue,
                project => ApplyIssueLabelsAsync(project.Id, issue.Id, input, cancellationToken), cancellationToken)
            : new TrackerGate<LabelOutcome>.Unreachable();

    /// <summary>The label first: the project to gate against is a property of the stored row.</summary>
    private async Task<TrackerGate<LabelOutcome>> OnLabelAsync(
        Guid userId, Guid labelId, Func<IssueLabelRow, Task<LabelOutcome>> write, CancellationToken cancellationToken) =>
        await db.Set<IssueLabelRow>().SingleOrDefaultAsync(label => label.Id == labelId, cancellationToken) is { } label
            ? await scope.GatedAsync(userId, label.ProjectId, Configure, _ => write(label), cancellationToken)
            : new TrackerGate<LabelOutcome>.Unreachable();

    private async Task<LabelOutcome> ApplyCreateAsync(
        Guid userId, Guid projectId, LabelInput input, CancellationToken cancellationToken)
    {
        if (LabelRules.Refusal(input) is { } refused)
        {
            return refused;
        }

        var name = input.Name.Trim();
        if (await TakenAsync(projectId, name, null, cancellationToken))
        {
            return new LabelOutcome.Duplicate(name);
        }

        var created = IssueLabelRow.Create(
            ids.NewId(), CompanyId, projectId, name, input.Color.Trim(), userId, time.GetUtcNow());
        db.Add(created);
        await db.SaveChangesAsync(cancellationToken);
        return new LabelOutcome.Written(View(created));
    }

    private async Task<LabelOutcome> ApplyUpdateAsync(IssueLabelRow label, LabelInput input, CancellationToken cancellationToken)
    {
        if (LabelRules.Refusal(input) is { } refused)
        {
            return refused;
        }

        var name = input.Name.Trim();
        if (await TakenAsync(label.ProjectId, name, label.Id, cancellationToken))
        {
            return new LabelOutcome.Duplicate(name);
        }

        label.Redefine(name, input.Color.Trim());
        await db.SaveChangesAsync(cancellationToken);
        return new LabelOutcome.Written(View(label));
    }

    private async Task<LabelOutcome> ApplyIssueLabelsAsync(
        Guid projectId, Guid issueId, IssueLabelsInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var known = await LabelsOfAsync(projectId, cancellationToken);
        var held = await db.Set<IssueLabelAssignmentRow>()
            .Where(assignment => assignment.IssueId == issueId)
            .ToListAsync(cancellationToken);
        var set = LabelSet.Replace(
            input.LabelIds, known.Select(label => label.Id), held.Select(assignment => assignment.LabelId));
        if (set.Foreign > 0)
        {
            // A field error, not a 404: the issue is reachable, and a 404 would say it had been deleted.
            return new LabelOutcome.Invalid(FieldErrors.One(
                "labelIds",
                $"{set.Foreign} of those labels belong to another project, or have been deleted since this issue was opened."));
        }

        db.RemoveRange(held.Where(assignment => set.Remove.Contains(assignment.LabelId)));
        var now = time.GetUtcNow();
        foreach (var labelId in set.Add)
        {
            db.Add(IssueLabelAssignmentRow.Of(CompanyId, issueId, labelId, now));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new LabelOutcome.Replaced(known.Where(label => set.Wanted.Contains(label.Id)).Select(View).ToList());
    }

    private async Task<bool> TakenAsync(Guid projectId, string name, Guid? excluding, CancellationToken cancellationToken) =>
        LabelRules.Taken(
            (await LabelsOfAsync(projectId, cancellationToken)).Select(label => (label.Id, label.Name)), name, excluding);

    private Task<List<IssueLabelRow>> LabelsOfAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<IssueLabelRow>()
            .Where(label => label.ProjectId == projectId)
            .OrderBy(label => label.Name).ThenBy(label => label.Id)
            .ToListAsync(cancellationToken);

    internal static Label View(IssueLabelRow label) => new(label.Color, label.Id, label.Name);
}
