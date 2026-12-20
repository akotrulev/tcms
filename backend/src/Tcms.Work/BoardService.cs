using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;
using SettingsEntity = Tcms.Project.Persistence.ProjectSettings;

namespace Tcms.Work;

/// <summary>
/// The three boards: a project's, the caller's own across every project they see, and a team's. All three are bounded by
/// the <em>caller's</em> project visibility; a team contributes only whose cards are kept.
/// </summary>
internal sealed class BoardService(
    TcmsDbContext db,
    ProjectScope scope,
    BoardFacts facts,
    AnnotationService annotations,
    IPeopleDirectory people,
    ITeamDirectory teams,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>One project's board, or null when the caller may not see the project.</summary>
    public Task<IReadOnlyList<BoardCard>?> ProjectBoardAsync(
        Guid userId, Guid projectId, bool mine, CancellationToken cancellationToken) =>
        ReadAsync("project", userId, projectId, async () =>
        {
            if (await scope.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
            {
                return null;
            }

            var cards = await AssembleAsync([project], userId, cancellationToken);
            return mine ? BoardCards.AssignedTo(cards, new HashSet<Guid> { userId }) : cards;
        });

    /// <summary>Everything assigned to the caller across the projects they may see. Never null: it names nothing.</summary>
    public async Task<IReadOnlyList<BoardCard>> PersonalBoardAsync(Guid userId, CancellationToken cancellationToken) =>
        await ReadAsync("personal", userId, null, async () =>
        {
            var visible = await scope.AllVisibleAsync(userId, cancellationToken);
            return BoardCards.AssignedTo(await AssembleAsync(visible, userId, cancellationToken), new HashSet<Guid> { userId });
        }) ?? [];

    /// <summary>
    /// A team's work, in one project or in every one the caller may see; null for a team that is not this company's and for
    /// a named project the caller may not see. The project gate comes before the empty-team answer.
    /// </summary>
    public Task<IReadOnlyList<BoardCard>?> TeamBoardAsync(
        Guid userId, Guid teamId, Guid? projectId, CancellationToken cancellationToken) =>
        ReadAsync("team", userId, projectId, async () =>
        {
            if (await teams.FindAsync(CompanyId, teamId, cancellationToken) is null)
            {
                return null;
            }

            IReadOnlyList<ProjectEntity> visible;
            if (projectId is not { } named)
            {
                visible = await scope.AllVisibleAsync(userId, cancellationToken);
            }
            else if (await scope.VisibleAsync(userId, named, cancellationToken) is { } project)
            {
                visible = [project];
            }
            else
            {
                return null;
            }

            var members = await facts.TeamMembersAsync(teamId, cancellationToken);
            return members.Count == 0
                ? []
                : BoardCards.AssignedTo(await AssembleAsync(visible, userId, cancellationToken), members);
        });

    private async Task<IReadOnlyList<BoardCard>?> ReadAsync(
        string board, Guid userId, Guid? projectId, Func<Task<IReadOnlyList<BoardCard>?>> read)
    {
        using var activity = WorkTelemetry.Source.StartActivity(WorkTelemetry.BoardReadSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(WorkTelemetry.BoardTag, board);
        if (projectId is { } project)
        {
            activity?.SetTag(TelemetryAttributes.ProjectId, project);
        }

        try
        {
            var cards = await read();
            activity?.SetTag(TelemetryAttributes.Outcome, cards is null ? "not_found" : "success");
            if (cards is null)
            {
                return null;
            }

            WorkTelemetry.BoardCards.Record(cards.Count);
            return BoardCards.Sorted(cards);
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>Every card of these already gated projects, in one query per source whatever their number.</summary>
    private async Task<IReadOnlyList<BoardCard>> AssembleAsync(
        IReadOnlyList<ProjectEntity> visible, Guid userId, CancellationToken cancellationToken)
    {
        if (visible.Count == 0)
        {
            return [];
        }

        var projectIds = visible.Select(project => project.Id).ToArray();
        var issues = await facts.AssignedIssuesAsync(projectIds, cancellationToken);
        var executions = await facts.AssignedExecutionsAsync(projectIds, cancellationToken);
        var flagged = await facts.CasesNeedingAttentionAsync(projectIds, cancellationToken);
        var reviews = await facts.PendingReviewsAsync(projectIds, cancellationToken);
        var quarantined = await facts.QuarantinedCasesAsync(projectIds, cancellationToken);

        var named = new[]
            {
                issues.Select(issue => issue.AssigneeId),
                executions.Select(execution => execution.AssigneeId),
                flagged.Select(flag => flag.OwnerId),
                reviews.Select(review => (Guid?)review.ReviewerId),
                reviews.Select(review => review.RequestedBy),
                quarantined.Select(flake => flake.OwnerId),
                quarantined.Select(flake => flake.QuarantinedBy),
            }
            .SelectMany(ids => ids)
            .OfType<Guid>()
            .ToHashSet();

        var rows = new BoardRows
        {
            ProjectKeys = visible.ToDictionary(project => project.Id, project => project.Key),
            Issues = issues,
            Moves = await facts.LegalMovesAsync(projectIds, cancellationToken),
            Executions = executions,
            Flagged = flagged,
            Reviews = reviews,
            Quarantined = quarantined,
            People = await people.ResolveAsync(CompanyId, named, cancellationToken),
            Annotations = (await annotations.OfAsync(userId, cancellationToken))
                .ToDictionary(note => (note.SourceType, note.SourceId), note => note.View),
            CloseGuarded = await CloseGuardedAsync(projectIds, cancellationToken),
        };
        return BoardCards.Assemble(rows, userId, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
    }

    /// <summary>A project with no settings row has no guard.</summary>
    private async Task<IReadOnlySet<Guid>> CloseGuardedAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        (await db.Set<SettingsEntity>().AsNoTracking()
            .Where(settings => projectIds.Contains(settings.ProjectId)
                && settings.ReviewEnabledIssue
                && !settings.AuthorMayApproveOwnWork)
            .Select(settings => settings.ProjectId)
            .ToListAsync(cancellationToken))
        .ToHashSet();
}
