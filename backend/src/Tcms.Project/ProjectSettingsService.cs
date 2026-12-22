using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ReviewEntity = Tcms.Project.Persistence.Review;
using ReviewParticipationEntity = Tcms.Project.Persistence.ReviewParticipation;
using SettingsEntity = Tcms.Project.Persistence.ProjectSettings;
using SettingsView = Tcms.Http.Contract.ProjectSettings;

namespace Tcms.Project;

/// <summary>
/// A project's review policy and time-tracking switch — the Java <c>ProjectSettingsService</c>. Read behind the project read
/// gate, written with <c>project:settings</c>; a project with no row reads as the defaults, and the first write creates it.
/// The review-impact read costs <c>project:settings</c> too: 404 for a project the caller cannot see, 403 for one they can.
/// </summary>
internal sealed class ProjectSettingsService(
    TcmsDbContext db,
    ProjectGate gate,
    IPeopleDirectory people,
    IEnumerable<IReviewImpactSource> impactSources,
    ICompanyContext companyContext,
    TimeProvider time) : IProjectSettingsService, IReleaseAreaLimits
{
    private const string ProjectSettings = "project:settings";
    private const string InReview = "IN_REVIEW";
    private const string Lgtm = "LGTM";

    /// <summary>The policy in force on <paramref name="projectId"/>: its row, or the defaults. Ungated — for a caller that has gated.</summary>
    public async Task<ReviewSettings> EffectiveAsync(Guid projectId, CancellationToken cancellationToken) =>
        (await FindRowAsync(projectId, cancellationToken))?.ToSettings() ?? SettingsEntity.Defaults;

    public async Task<int?> OfAsync(Guid projectId, CancellationToken cancellationToken) =>
        await FindRowAsync(projectId, cancellationToken) is { } row
            ? row.ReleaseAreaLimit
            : SettingsEntity.DefaultReleaseAreaLimit;

    public async Task<SettingsView?> FindAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (await gate.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return null;
        }

        return await FindRowAsync(project.Id, cancellationToken) is { } row
            ? await ViewAsync(row, cancellationToken)
            : ViewOf(
                project.Id, SettingsEntity.Defaults, SettingsEntity.DefaultTrackTime, SettingsEntity.DefaultReleaseAreaLimit, null, null);
    }

    public async Task<SettingsWrite> UpdateAsync(
        Guid userId, Guid projectId, ProjectSettingsBody? body, CancellationToken cancellationToken)
    {
        switch (await gate.WriteGrantedAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case GateResult.Allowed { Project: var project }:
                return await ApplyAsync(userId, project.Id, body, cancellationToken);
            case GateResult.Denied:
                return new SettingsWrite.Forbidden();
            default:
                return new SettingsWrite.NotFound();
        }
    }

    /// <summary>
    /// What turning review off or on would touch: open reviews per subject type, reviews a peer other than the submitter has
    /// passed, and whatever the registered <see cref="IReviewImpactSource"/>s add (none until plans 028/029).
    /// </summary>
    public async Task<ImpactRead> ReviewImpactAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        switch (await gate.ReadGrantedAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case GateResult.Allowed { Project: var project }:
                return new ImpactRead.Allowed(await ImpactOfAsync(project.Id, cancellationToken));
            case GateResult.Denied:
                return new ImpactRead.Denied();
            default:
                return new ImpactRead.Unreachable();
        }
    }

    private async Task<ReviewImpact> ImpactOfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var policy = await EffectiveAsync(projectId, cancellationToken);
        var open = await db.Set<ReviewEntity>().AsNoTracking()
            .Where(review => review.ProjectId == projectId && review.State == InReview)
            .GroupBy(review => review.SubjectType)
            .Select(group => new { SubjectType = group.Key, Open = group.Count() })
            .ToDictionaryAsync(row => row.SubjectType, row => row.Open, cancellationToken);
        var awaitingFinal = await db.Set<ReviewEntity>().AsNoTracking()
            .Where(review => review.ProjectId == projectId && review.State == InReview)
            .Where(review => db.Set<ReviewParticipationEntity>().Any(participation =>
                participation.ReviewId == review.Id
                && participation.Verdict == Lgtm
                && review.CreatedBy != null
                && participation.UserId != review.CreatedBy))
            .CountAsync(cancellationToken);
        var draftDocPages = 0;
        var blocked = new Dictionary<Guid, PlansBlockedFromRunning>();
        foreach (var source in impactSources)
        {
            draftDocPages += await source.DraftDocPagesAsync(projectId, cancellationToken);
            foreach (var plan in await source.PlansBlockedFromRunningAsync(projectId, policy, cancellationToken))
            {
                blocked.TryAdd(plan.PlanId, plan);
            }
        }

        return new ReviewImpact(
            awaitingFinalApproval: awaitingFinal,
            casesInReview: open.GetValueOrDefault("CASE"),
            docsInReview: open.GetValueOrDefault("DOC"),
            draftDocPages: draftDocPages,
            plansBlockedFromRunning: [.. blocked.Values],
            plansInReview: open.GetValueOrDefault("PLAN"),
            suitesInReview: open.GetValueOrDefault("SUITE"));
    }

    private async Task<SettingsWrite> ApplyAsync(
        Guid userId, Guid projectId, ProjectSettingsBody? body, CancellationToken cancellationToken)
    {
        var validated = SettingsEdit.Validate(body);
        if (validated is SettingsEdit.Outcome.Invalid invalid)
        {
            return new SettingsWrite.Invalid(invalid.Errors);
        }

        var edit = ((SettingsEdit.Outcome.Valid)validated).Edit;
        var now = time.GetUtcNow();
        var row = await FindRowAsync(projectId, cancellationToken);
        if (row is null)
        {
            row = SettingsEntity.Initial(CompanyId, projectId, now);
            db.Add(row);
        }

        row.Apply(edit.Settings, edit.TrackTime, userId, now);
        if (edit.Limit is { Sent: true, Value: var limit })
        {
            row.LimitAreas(limit);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new SettingsWrite.Updated(await ViewAsync(row, cancellationToken));
    }

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private Task<SettingsEntity?> FindRowAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<SettingsEntity>().FirstOrDefaultAsync(settings => settings.ProjectId == projectId, cancellationToken);

    private async Task<SettingsView> ViewAsync(SettingsEntity row, CancellationToken cancellationToken)
    {
        UserRef? editor = null;
        if (row.UpdatedBy is { } editorId)
        {
            var resolved = await people.ResolveAsync(CompanyId, [editorId], cancellationToken);
            editor = resolved.GetValueOrDefault(editorId);
        }

        return ViewOf(
            row.ProjectId,
            row.ToSettings(),
            row.TrackTime,
            row.ReleaseAreaLimit,
            editor,
            new DateTimeOffset(DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc)));
    }

    private static SettingsView ViewOf(
        Guid projectId, ReviewSettings settings, bool trackTime, int? releaseAreaLimit, UserRef? updatedBy, DateTimeOffset? updatedAt) =>
        new(
            authorMayApproveOwnWork: settings.AuthorMayApproveOwnWork,
            editAfterApproval: ContractEnum.Parse<EditAfterApproval>(settings.EditAfterApproval),
            projectId: projectId,
            releaseAreaLimit: releaseAreaLimit,
            requireApprovedCaseForRun: settings.RequireApprovedCaseForRun,
            requiredPeerReviews: settings.RequiredPeerReviews,
            reviewEnabledCase: settings.ReviewEnabledCase,
            reviewEnabledDoc: settings.ReviewEnabledDoc,
            reviewEnabledIssue: settings.ReviewEnabledIssue,
            reviewEnabledPlan: settings.ReviewEnabledPlan,
            reviewEnabledSuite: settings.ReviewEnabledSuite,
            trackTime: trackTime,
            updatedAt: updatedAt,
            updatedBy: updatedBy);

    /// <summary>What the review-impact read came to — the Java <c>GateResult&lt;ReviewImpactView&gt;</c>.</summary>
    internal abstract record ImpactRead
    {
        private ImpactRead()
        {
        }

        public sealed record Allowed(ReviewImpact View) : ImpactRead;

        public sealed record Denied : ImpactRead;

        public sealed record Unreachable : ImpactRead;
    }
}
