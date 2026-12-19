using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project.Persistence;
using AssignmentEntity = Tcms.Project.Persistence.ReviewAssignment;
using CommentEntity = Tcms.Project.Persistence.ReviewComment;
using ReviewView = Tcms.Http.Contract.Review;

namespace Tcms.Project.UnitTests;

/// <summary>Reviews as the wire shows them — the Java <c>render</c> and <c>threads</c> — and each write outcome's status.</summary>
[TestFixture]
public sealed class ReviewRenderingTests
{
    private static readonly Guid Submitter = TestIds.Next();
    private static readonly Guid Peer = TestIds.Next();
    private static readonly UserRef SubmitterRef = new(null, "L. Lead of Acme", "lead@acme.test", Submitter);
    private static readonly UserRef PeerRef = new(null, "E. Engineer", "engineer@acme.test", Peer);

    private static readonly IReadOnlyDictionary<Guid, UserRef> People =
        new Dictionary<Guid, UserRef> { [Submitter] = SubmitterRef, [Peer] = PeerRef };

    private static CommentEntity Comment(Persistence.Review review, Guid? parentId, string body) =>
        CommentEntity.Of(TestIds.Next(), review.CompanyId, review.Id, parentId, body, Peer, ReviewTestRows.At);

    private static ReviewView RenderOne(ReviewRows rows, IReadOnlyDictionary<Guid, TeamRef>? teams = null) =>
        ReviewRendering.Render(rows, People, teams ?? new Dictionary<Guid, TeamRef>()).Single();

    [Test]
    public void Should_RenderTheReviewAndItsTrail_When_ItWasApproved()
    {
        var review = ReviewTestRows.Open(Submitter, subjectType: ReviewSubjectType.Plan);
        review.Approve(Peer, ReviewTestRows.At.AddHours(1));
        var lgtm = ReviewTestRows.Peer(review, Peer, ReviewVerdicts.Lgtm);

        var view = RenderOne(new ReviewRows([review], [lgtm], [], []));

        Assert.Multiple(() =>
        {
            Assert.That(view.SubjectType, Is.EqualTo(Http.Contract.ReviewSubjectType.PLAN));
            Assert.That(view.State, Is.EqualTo(ReviewState.APPROVED));
            Assert.That(view.SubmittedBy, Is.EqualTo(SubmitterRef));
            Assert.That(view.ApprovedBy, Is.EqualTo(PeerRef));
            Assert.That(view.ApprovedAt, Is.EqualTo(ReviewTestRows.At.AddHours(1)));
            Assert.That(view.CreatedAt, Is.EqualTo(ReviewTestRows.At));
            Assert.That(view.Participations.Select(row => (row.Kind, row.Verdict, row.User)),
                Is.EqualTo(new[] { (ReviewParticipationKind.PEER_REVIEW, ReviewVerdict.LGTM, (UserRef?)PeerRef) }));
        });
    }

    [Test]
    public void Should_RenderNullsNotDropRows_When_APersonNoLongerResolves()
    {
        var review = ReviewTestRows.Open(TestIds.Next());

        var view = RenderOne(new ReviewRows([review], [], [], []));

        Assert.Multiple(() =>
        {
            Assert.That(view.SubmittedBy, Is.Null);
            Assert.That(view.ApprovedBy, Is.Null);
            Assert.That(view.ApprovedAt, Is.Null);
        });
    }

    [Test]
    public void Should_RenderEachAssigneeOnItsOwnArm_When_APersonAndATeamWereAsked()
    {
        var review = ReviewTestRows.Open(Submitter);
        var team = new TeamRef(TestIds.Next(), "QA");
        var person = AssignmentEntity.OfUser(TestIds.Next(), review.CompanyId, review.Id, Peer, Submitter, ReviewTestRows.At);
        var asTeam = AssignmentEntity.OfTeam(TestIds.Next(), review.CompanyId, review.Id, team.Id, null, ReviewTestRows.At);

        var view = RenderOne(new ReviewRows([review], [], [], [person, asTeam]), new Dictionary<Guid, TeamRef> { [team.Id] = team });

        Assert.That(view.Assignees.Select(row => (row.User, row.Team, row.AssignedBy)), Is.EqualTo(new[]
        {
            ((UserRef?)PeerRef, (TeamRef?)null, (UserRef?)SubmitterRef),
            (null, team, null),
        }));
    }

    [Test]
    public void Should_NestRepliesUnderTheirRootInOrder_When_ACommentThreadIsRendered()
    {
        var review = ReviewTestRows.Open(Submitter);
        var root = Comment(review, null, "Root");
        var first = Comment(review, root.Id, "First");
        var second = Comment(review, root.Id, "Second");
        var other = Comment(review, null, "Other");
        root.Resolve(true, Submitter, ReviewTestRows.At);

        var threads = ReviewRendering.Threads([root, first, other, second], People);

        Assert.Multiple(() =>
        {
            Assert.That(threads.Select(thread => thread.Body), Is.EqualTo(new[] { "Root", "Other" }));
            Assert.That(threads[0].Replies.Select(reply => reply.Body), Is.EqualTo(new[] { "First", "Second" }));
            Assert.That(threads[0].ResolvedBy, Is.EqualTo(SubmitterRef));
            Assert.That(threads[1].Replies, Is.Empty);
        });
    }

    [Test]
    public void Should_SurfaceAnOrphanedReplyAsARoot_When_ItsRootIsNotInTheList()
    {
        var review = ReviewTestRows.Open(Submitter);
        var orphan = Comment(review, TestIds.Next(), "Orphan");

        var threads = ReviewRendering.Threads([orphan], People);

        Assert.That(threads.Select(thread => thread.Body), Is.EqualTo(new[] { "Orphan" }), "a remark nothing renders is one nobody can answer");
    }

    [Test]
    public void Should_NameEveryPersonAndTeamOnce_When_TheRowsAreAskedWhoToResolve()
    {
        var review = ReviewTestRows.Open(Submitter);
        review.Approve(Peer, ReviewTestRows.At);
        var asker = TestIds.Next();
        var team = TestIds.Next();
        var comment = Comment(review, null, "Root");
        comment.Resolve(true, asker, ReviewTestRows.At);
        var rows = new ReviewRows(
            [review, ReviewTestRows.Open(null)],
            [ReviewTestRows.Peer(review, Peer, ReviewVerdicts.Lgtm)],
            [comment],
            [
                AssignmentEntity.OfUser(TestIds.Next(), review.CompanyId, review.Id, Peer, asker, ReviewTestRows.At),
                AssignmentEntity.OfTeam(TestIds.Next(), review.CompanyId, review.Id, team, null, ReviewTestRows.At),
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(rows.PeopleIds(), Is.EquivalentTo(new[] { Submitter, Peer, asker }));
            Assert.That(rows.TeamIds(), Is.EqualTo(new[] { team }));
        });
    }

    [Test]
    public void Should_MapEveryReviewWrite_When_RenderedForTheWire()
    {
        var view = RenderOne(new ReviewRows([ReviewTestRows.Open(Submitter)], [], [], []));
        IResult[] rendered =
        [
            ReviewEndpoints.Render(new ReviewWrite.Recorded(view), StatusCodes.Status201Created, "x"),
            ReviewEndpoints.Render(new ReviewWrite.Recorded(view), StatusCodes.Status200OK, "x"),
            ReviewEndpoints.Render(new ReviewWrite.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["verdict"] = ["no"] }), 201, "x"),
            ReviewEndpoints.Render(new ReviewWrite.Closed("ended"), 201, "x"),
            ReviewEndpoints.Render(new ReviewWrite.Forbidden(), 201, "x"),
            ReviewEndpoints.Render(new ReviewWrite.NotFound(), 201, "x"),
        ];

        Assert.That(rendered.Select(StatusOf), Is.EqualTo(new[] { 201, 200, 400, 409, 403, 404 }));
    }

    [Test]
    public void Should_SayWhatTheCallerCannotDoWithoutNamingTheKey_When_AReviewWriteIsRefused()
    {
        var problem = ProblemOf(ReviewEndpoints.Render(new ReviewWrite.Forbidden(), 201, ReviewEndpoints.ForbiddenComment));

        Assert.Multiple(() =>
        {
            Assert.That(problem.Detail, Is.EqualTo("You do not have permission to comment on this project's work."));
            Assert.That(problem.Permission, Is.Null, "naming the key publishes the catalogue to the caller not entitled to it");
        });
    }

    [Test]
    public void Should_TitleTheConflictReviewClosed_When_TheReviewHasEnded() =>
        Assert.That(ProblemOf(ReviewEndpoints.Render(new ReviewWrite.Closed("ended"), 201, "x")).Title, Is.EqualTo("Review closed"));

    private static int StatusOf(IResult result) => result switch
    {
        IStatusCodeHttpResult { StatusCode: { } status } => status,
        ProblemResult problem => problem.Problem.Status,
        _ => throw new AssertionException($"no status on {result.GetType().Name}"),
    };

    private static Problem ProblemOf(IResult result) =>
        result is ProblemResult problem ? problem.Problem : throw new AssertionException($"not a problem: {result.GetType().Name}");
}
