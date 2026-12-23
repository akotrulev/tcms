using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Proposals;
using Tcms.Repository.Suites;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;

namespace Tcms.Server.Seeding;

/// <summary>
/// Moves what <see cref="DemoRepositorySeeder"/> made through its lifecycle — most cases approved, the full project's first two
/// left in review, one a draft; all suites but the last approved; on the full project an AI proposal awaiting a decision.
/// </summary>
/// <remarks>
/// Cases move before suites, because a suite is approved on the strength of the cases in it. A refused move is ignored, as the
/// Java ignored it: a forced second run asks approved cases to move again.
/// </remarks>
public sealed class DemoLifecycleSeeder(
    IDemoStore store,
    ICaseStatusService caseStatuses,
    ISuiteStatusService suiteStatuses,
    IReviewWriteService reviews,
    IAiProposalService proposals)
{
    private const string InReview = "IN_REVIEW";
    private const string Approved = "APPROVED";

    public async Task SeedAsync(
        DemoCast cast,
        DemoSeedPlan.ProjectSpec spec,
        Guid projectId,
        DemoRepository repository,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(report);
        var full = spec.Depth == DemoSeedPlan.Depth.Full;

        await CasesAsync(cast, projectId, repository.Cases, full, report, label, cancellationToken);
        await ApproveSuitesAsync(cast, projectId, [.. repository.SuiteIds.Values], cancellationToken);
        if (full)
        {
            await ProposalAsync(cast, projectId, repository.SuiteIds, report, label, cancellationToken);
        }
    }

    private async Task CasesAsync(
        DemoCast cast,
        Guid projectId,
        IReadOnlyList<TestCase> cases,
        bool full,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        var inReview = 0;
        var approved = 0;
        foreach (var (index, view) in cases.SkipLast(1).Index())
        {
            await MoveCaseAsync(cast.Engineer, projectId, view.Id, InReview, cancellationToken);
            inReview++;
            if (full && index < 2)
            {
                await OpenReviewAsync(cast, projectId, view.Id, cancellationToken);
                continue;
            }

            await MoveCaseAsync(cast.Lead, projectId, view.Id, Approved, cancellationToken);
            approved++;
        }

        report.Line(label, $"{approved} cases approved, {inReview - approved} in review, 1 left as a draft");
    }

    private async Task MoveCaseAsync(
        Guid userId, Guid projectId, Guid caseId, string status, CancellationToken cancellationToken)
    {
        store.Forget();
        await caseStatuses.SetStatusAsync(userId, projectId, caseId, new CaseStatusBody(status), cancellationToken);
    }

    /// <summary>Somebody to review it, a comment on it, and a second peer's verdict, where the move opened a review.</summary>
    /// <remarks>
    /// Under the default policy the demo projects keep (plan 033 D28) no review opens, so there is nothing to write on. The
    /// Java's verdict, <c>ENDORSED</c>, is not one the service takes either.
    /// </remarks>
    private async Task OpenReviewAsync(DemoCast cast, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        store.Forget();
        var open = await reviews.FindForSubjectAsync(
            cast.Lead, projectId, ReviewSubjectType.Case, caseId, cancellationToken);
        if (open is not [var review, ..])
        {
            return;
        }

        store.Forget();
        await reviews.AssignAsync(
            cast.Engineer, projectId, review.Id, new ReviewAssignmentBody(cast.Lead, null), cancellationToken);
        store.Forget();
        await reviews.CommentAsync(
            cast.Lead,
            projectId,
            review.Id,
            new ReviewCommentBody(
                "Step 3 needs the expected total spelled out — 34.00 including delivery, or excluding it?", null),
            cancellationToken);
        store.Forget();
        await reviews.RecordAsync(
            cast.Tester,
            projectId,
            review.Id,
            new ReviewParticipationBody("ENDORSED", "Reads correctly to me, subject to the total above."),
            cancellationToken);
    }

    private async Task ApproveSuitesAsync(
        DemoCast cast, Guid projectId, IReadOnlyList<Guid> suiteIds, CancellationToken cancellationToken)
    {
        foreach (var suiteId in suiteIds.SkipLast(1))
        {
            store.Forget();
            await suiteStatuses.SetStatusAsync(
                cast.Engineer, projectId, suiteId, new SuiteStatusBody(InReview), cancellationToken);
            store.Forget();
            await suiteStatuses.SetStatusAsync(cast.Lead, projectId, suiteId, new SuiteStatusBody(Approved), cancellationToken);
        }
    }

    /// <summary>No <c>verifies</c>: it is filed before any page has a block a claim could name.</summary>
    private async Task ProposalAsync(
        DemoCast cast,
        Guid projectId,
        OrderedDictionary<string, Guid> suiteIds,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        const string Title = "Gift-card balance is applied before the card is charged";
        var proposed = new CaseRequest(
            Title,
            suiteIds.TryGetValue(DemoContent.Checkout, out var checkout) ? checkout : null,
            null,
            "Derived from the payments service's ordering rules.",
            null,
            StepFormat.STRUCTURED,
            Priority.HIGH,
            Priority.MEDIUM,
            AutomationStatus.TO_BE_AUTOMATED,
            null,
            null,
            180,
            [
                new StepRequest(
                    null, null, "Pay for a 40.00 basket with a 25.00 gift card and a saved card", null,
                    "The card is charged 15.00 and the gift card is emptied.", null, null),
            ],
            null,
            [],
            ["checkout", "payments"],
            null,
            null,
            [],
            [],
            []);

        store.Forget();
        var outcome = await proposals.FileAsync(
            cast.Engineer,
            projectId,
            new AiProposalBody(proposed, ProposalVerdict.GROUNDED, null, null, null, null),
            DemoIdempotency.Key(projectId, "proposal", Title),
            cancellationToken);
        if (outcome is ProposalWrite.Filed)
        {
            report.Line(label, "1 AI proposal awaiting a decision");
        }
    }
}
