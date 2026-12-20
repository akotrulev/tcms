using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Work;

/// <summary>
/// <c>GET /api/v1/board</c>: the derived work, what keeps a card off it, and its project, personal and team scopes. Ports the
/// Java <c>work.BoardEndpointTest</c> (plan 030 Q3), one nested fixture per nested class of the Java. Every assertion goes
/// through HTTP over seeded rows, on both backends.
/// </summary>
/// <remarks>One case is added: the anonymous <c>401</c> of the board and of a card annotation.</remarks>
public static class BoardEndpointTests
{
    [TestFixture]
    public sealed class Shape : WorkBoardFixture
    {
        private Task<RestSharp.RestResponse> RawBoardAsync() =>
            Api.Boards(Lead).ReadRawAsync(new BoardQuery { ProjectId = World.Project, Mine = false }, Cancellation);

        [Test]
        public async Task Should_ServeEveryRequiredMember_When_TheBoardIsRead()
        {
            var response = await RawBoardAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(
                new ServedJson(response.Content!).CommonItemNames(),
                Is.SupersetOf(new[]
                {
                    "id", "derived", "kind", "title", "status", "priority", "overdue", "projectId", "projectKey", "allowedTransitions",
                }));
        }

        [Test]
        public async Task Should_NameEveryStatusAndGiveItAKind_When_TheBoardIsRead()
        {
            var response = await RawBoardAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var served = new ServedJson(response.Content!);
            Assert.Multiple(() =>
            {
                Assert.That(served.ItemTexts("status", "name"), Is.Not.Empty.And.None.Empty);
                Assert.That(served.ItemTexts("status", "kind"), Is.All.AnyOf("NOT_STARTED", "IN_PROGRESS", "DONE"));
            });
        }
    }

    [TestFixture]
    public sealed class Derived : WorkBoardFixture
    {
        private IReadOnlyList<BoardCard> board = null!;

        [SetUp]
        public async Task ReadTheLeadsProjectBoard() => board = await ProjectBoardAsync(Lead, World.Project);

        [Test]
        public void Should_DeriveAnExecutionCard_When_TheExecutionIsOutstandingInALiveRun() =>
            Assert.That(board.KeysOfKind(BoardCardKind.EXECUTION), Is.EqualTo(new[] { "TC-1" }));

        [Test]
        public void Should_DeriveNoCard_When_TheExecutionIsAlreadyRecorded() =>
            Assert.That(board.KeysOfKind(BoardCardKind.EXECUTION), Does.Not.Contain("TC-2"));

        [Test]
        public void Should_DeriveNoCard_When_TheRunIsClosed() =>
            Assert.That(board.KeysOfKind(BoardCardKind.EXECUTION), Does.Not.Contain("TC-3"));

        [Test]
        public void Should_NameTheSignal_When_ACasesHealthOpensACard() =>
            Assert.That(board.CardOfKind(BoardCardKind.CASE_MAINTENANCE, "TC-4").Description, Does.Contain("NEVER_EXECUTED"));

        [Test]
        public void Should_OfferNoMoves_When_TheCardIsDerived()
        {
            var derived = board.Where(card => card.Derived).ToList();

            Assert.That(derived, Is.Not.Empty);
            Assert.That(derived.SelectMany(card => card.AllowedTransitions), Is.Empty);
        }

        [Test]
        public void Should_NameItsSourceInItsId_When_TheCardIsDerived()
        {
            var execution = board.CardOfKind(BoardCardKind.EXECUTION, "TC-1");

            Assert.Multiple(() =>
            {
                Assert.That(execution.Id, Does.StartWith("execution:"));
                Assert.That(execution.SourceType, Is.EqualTo("EXECUTION"));
            });
        }
    }

    [TestFixture]
    public sealed class Reviews : WorkBoardFixture
    {
        private Task<IReadOnlyList<BoardCard>> LeadsBoardAsync() => ProjectBoardAsync(Lead, World.Project);

        private Task<IReadOnlyList<BoardCard>> LeadsOwnAsync() => ProjectBoardAsync(Lead, World.Project, mine: true);

        [Test]
        public async Task Should_ShowTheRequestOnTheBoard_When_AReviewIsOpen()
        {
            var card = (await LeadsBoardAsync()).CardOfKind(BoardCardKind.REVIEW, "TC-5");

            Assert.Multiple(() =>
            {
                Assert.That(card.Title, Is.EqualTo("Case TC-5"));
                Assert.That(card.SourceType, Is.EqualTo("CASE"));
                Assert.That(card.SourceId, Is.EqualTo(World.UnderReview));
                Assert.That(card.Id, Is.EqualTo($"review:{World.OpenReview:D}:{World.Lead:D}"));
                Assert.That(card.Status.Name, Is.EqualTo("To do"));
                Assert.That(card.Status.Kind, Is.EqualTo(IssueStatusKind.NOT_STARTED));
            });
        }

        [Test]
        public async Task Should_NameWhoAsked_When_AReviewCardIsDerived() =>
            Assert.That(
                (await LeadsBoardAsync()).CardOfKind(BoardCardKind.REVIEW, "TC-5").Description,
                Is.EqualTo("Review requested by V. Viewer (Acme)"));

        [Test]
        public async Task Should_ReachTheTeamsMember_When_ATeamIsAsked()
        {
            var board = await ProjectBoardAsync(Viewer, World.Project, mine: true);

            Assert.That(board.KeysOfKind(BoardCardKind.REVIEW), Is.EqualTo(new[] { "TS-1" }));
        }

        [Test]
        public async Task Should_NameTheSuite_When_TheSubjectIsNotACase()
        {
            var card = (await LeadsBoardAsync()).CardOfKind(BoardCardKind.REVIEW, "TS-1");

            Assert.Multiple(() =>
            {
                Assert.That(card.SourceType, Is.EqualTo("SUITE"));
                Assert.That(card.Title, Is.EqualTo("Root"));
                Assert.That(card.SourceId, Is.EqualTo(World.Suite));
            });
        }

        [Test]
        public async Task Should_ShowOneCard_When_APersonIsAskedDirectlyAndThroughATeam() =>
            Assert.That((await LeadsOwnAsync()).KeysOfKind(BoardCardKind.REVIEW), Has.Exactly(1).EqualTo("TS-1"));

        [Test]
        public async Task Should_DropTheCard_When_TheReviewerHasAnswered() =>
            Assert.That((await LeadsOwnAsync()).KeysOfKind(BoardCardKind.REVIEW), Does.Not.Contain("TC-6"));

        [Test]
        public async Task Should_DropTheCard_When_TheReviewIsClosed() =>
            Assert.That((await LeadsOwnAsync()).KeysOfKind(BoardCardKind.REVIEW), Does.Not.Contain("TC-7"));

        [Test]
        public async Task Should_CardOnlyTheOutstandingRequests_When_SomeAreAnsweredClosedOrDeleted() =>
            Assert.That(
                (await LeadsOwnAsync()).KeysOfKind(BoardCardKind.REVIEW),
                Is.EquivalentTo(new[] { "TC-5", "TS-1" }));

        [Test]
        public async Task Should_ShowEveryReviewersCard_When_TheBoardIsTheProjects()
        {
            var suiteReviews = (await LeadsBoardAsync())
                .Where(card => card.Kind == BoardCardKind.REVIEW && card.LinkedKey == "TS-1")
                .ToList();

            Assert.That(suiteReviews.AssigneeIds(), Is.EquivalentTo(new Guid?[] { World.Lead, World.Viewer }));
        }

        [Test]
        public async Task Should_KeepOtherCompaniesOut_When_TheyKeyTheirCasesTheSame()
        {
            var board = await LeadsBoardAsync();

            Assert.That(board, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                Assert.That(board.Select(card => card.ProjectId), Is.All.EqualTo(World.Project));
                Assert.That(board.KeysOfKind(BoardCardKind.REVIEW), Does.Not.Contain("TC-1"));
            });
        }

        [Test]
        public async Task Should_OfferNoMoves_When_TheCardIsAReview()
        {
            var reviews = (await LeadsBoardAsync()).Where(card => card.Kind == BoardCardKind.REVIEW).ToList();

            Assert.That(reviews, Is.Not.Empty);
            Assert.That(reviews.SelectMany(card => card.AllowedTransitions), Is.Empty);
        }
    }

    [TestFixture]
    public sealed class Quarantine : WorkBoardFixture
    {
        private Task<IReadOnlyList<BoardCard>> LeadsBoardAsync() => ProjectBoardAsync(Lead, World.Project);

        [Test]
        public async Task Should_CardTheQuarantine_When_ACaseIsHeldAsFlaky()
        {
            var card = (await LeadsBoardAsync()).CardOfKind(BoardCardKind.QUARANTINE, "TC-12");

            Assert.Multiple(() =>
            {
                Assert.That(card.Id, Is.EqualTo($"quarantine:{World.Quarantined:D}"));
                Assert.That(card.SourceType, Is.EqualTo("CASE"));
                Assert.That(card.Description, Does.Contain("Flaky on Firefox").And.Contains("Lead"));
                Assert.That(card.Status.Name, Is.EqualTo("To do"));
                Assert.That(card.Status.Kind, Is.EqualTo(IssueStatusKind.NOT_STARTED));
            });
        }

        [Test]
        public async Task Should_CardOnlyLiveQuarantines_When_OneIsReleasedAndOneCaseIsDeleted() =>
            Assert.That(
                (await LeadsBoardAsync()).KeysOfKind(BoardCardKind.QUARANTINE),
                Is.EquivalentTo(new[] { "TC-4", "TC-12" }));

        [Test]
        public async Task Should_ShowTwoCards_When_ACaseNeedsMaintenanceAndIsQuarantined()
        {
            var cards = (await LeadsBoardAsync()).Where(card => card.LinkedKey == "TC-4").ToList();

            Assert.That(
                cards.Select(card => card.Id),
                Is.EquivalentTo(new[] { $"case:{World.Flagged:D}", $"quarantine:{World.Flagged:D}" }));
        }

        [Test]
        public async Task Should_PutTheDebtOnTheOwnersBoard_When_SomeoneElseQuarantinedTheCase()
        {
            var owners = await ProjectBoardAsync(Viewer, World.Project, mine: true);
            var deciders = await ProjectBoardAsync(Lead, World.Project, mine: true);

            Assert.Multiple(() =>
            {
                Assert.That(owners.KeysOfKind(BoardCardKind.QUARANTINE), Is.EqualTo(new[] { "TC-12" }));
                Assert.That(deciders.KeysOfKind(BoardCardKind.QUARANTINE), Does.Not.Contain("TC-12"));
            });
        }

        [Test]
        public async Task Should_OfferNoMoves_When_TheCardIsAQuarantine() =>
            Assert.That(
                (await LeadsBoardAsync()).CardOfKind(BoardCardKind.QUARANTINE, "TC-12").AllowedTransitions,
                Is.Empty);
    }

    [TestFixture]
    public sealed class Gates : WorkBoardFixture
    {
        private Task<RestSharp.RestResponse> ReadAsync(string session, Guid projectId) =>
            Api.Boards(session).ReadRawAsync(new BoardQuery { ProjectId = projectId, Mine = false }, Cancellation);

        [Test]
        public async Task Should_ReadTheBoard_When_TheCallerIsAMember() =>
            Assert.That(await ProjectBoardAsync(Viewer, World.Project), Is.Not.Empty);

        [Test]
        public async Task Should_Answer404_When_TheMemberHoldsNoGrant()
        {
            var response = await ReadAsync(NoGrant, World.Project);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheProjectIsASiblingTheCallerCannotSee()
        {
            var response = await ReadAsync(Lead, World.OtherProject);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheProjectIsAnotherCompanys()
        {
            var response = await ReadAsync(Lead, World.UmbraProject);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [TestCase(RestSharp.Method.Get, "/api/v1/board?mine=true")]
        [TestCase(RestSharp.Method.Put, "/api/v1/board/annotations/ISSUE/11111111-1111-4111-8111-111111111111")]
        public async Task Should_Answer401_When_NoTokenIsSent(RestSharp.Method method, string path)
        {
            var response = await Api.Operations(string.Empty).SendRawAsync(method, path, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
        }
    }

    [TestFixture]
    public sealed class Mine : WorkBoardFixture
    {
        [Test]
        public async Task Should_KeepOnlyTheCallersIssuesAndDerivedWork_When_TheProjectBoardIsNarrowedToMine()
        {
            var board = await ProjectBoardAsync(Lead, World.Project, mine: true);

            Assert.That(board, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                Assert.That(board.AssigneeIds(), Is.All.EqualTo(World.Lead));
                Assert.That(board.Titles(), Has.None.Contains("Nobody's"));
            });
        }
    }

    [TestFixture]
    public sealed class MyWork : WorkBoardFixture
    {
        [Test]
        public async Task Should_GatherEveryVisibleProject_When_NoProjectIsNamed() =>
            Assert.That(
                (await MyWorkAsync(Lead)).KeysOfKind(BoardCardKind.EXECUTION),
                Is.EquivalentTo(new[] { "TC-1", "TC-10" }));

        [Test]
        public async Task Should_LeaveOutAnUngrantedProject_When_TheCallerIsAssignedWorkInIt()
        {
            var board = await MyWorkAsync(Lead);

            Assert.That(board, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                Assert.That(board.Titles(), Has.None.EqualTo("Case TC-9"));
                Assert.That(board.KeysOfKind(BoardCardKind.EXECUTION), Does.Not.Contain("TC-9"));
            });
        }

        [Test]
        public async Task Should_LeaveOutOtherCompanies_When_TheSamePersonIsAskedThere()
        {
            var board = await MyWorkAsync(Lead);

            Assert.That(board, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                Assert.That(board.KeysOfKind(BoardCardKind.REVIEW), Does.Not.Contain("TC-1"));
                Assert.That(board.ProjectKeys(), Does.Not.Contain("BRDU"));
            });
        }

        [Test]
        public async Task Should_HoldOnlyTheCallersCards_When_TheBoardIsPersonal()
        {
            var board = await MyWorkAsync(Lead);

            Assert.That(board, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                Assert.That(board.AssigneeIds(), Is.All.EqualTo(World.Lead));
                Assert.That(board.Titles(), Has.None.EqualTo("Nobody's").And.None.EqualTo("Viewer's issue"));
            });
        }

        [Test]
        public async Task Should_NameEachCardsProject_When_TheBoardSpansTwo()
        {
            var board = await MyWorkAsync(Lead);

            Assert.That(
                board.Select(card => (card.ProjectId, card.ProjectKey)).Distinct(),
                Is.EquivalentTo(new[] { (World.Project, "BRDA"), (World.SecondProject, "BRDC") }));
        }

        [Test]
        public async Task Should_AnswerAnEmptyBoard_When_TheCallerHoldsNoGrants() =>
            Assert.That(await MyWorkAsync(NoGrant), Is.Empty);

        [Test]
        public async Task Should_Answer400NamingBothWays_When_NoScopeIsGiven()
        {
            var response = await Api.Boards(Lead).ReadRawAsync(new BoardQuery(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(response.Content, Does.Contain("projectId").And.Contains("mine=true"));
        }

        [Test]
        public async Task Should_KeepTheProjectBoardNarrow_When_ThePersonalBoardSpansProjects() =>
            Assert.That(
                (await ProjectBoardAsync(Lead, World.Project)).KeysOfKind(BoardCardKind.EXECUTION),
                Is.EqualTo(new[] { "TC-1" }));
    }

    [TestFixture]
    public sealed class TeamBoard : WorkBoardFixture
    {
        private Task<IReadOnlyList<BoardCard>> DeliveryBoardAsync(string session, Guid? projectId = null) =>
            TeamBoardAsync(session, World.DeliveryTeam, projectId);

        private Task<RestSharp.RestResponse> RawTeamBoardAsync(Guid teamId, Guid? projectId = null, bool? mine = null) =>
            Api.Boards(Lead).ReadRawAsync(new BoardQuery { TeamId = teamId, ProjectId = projectId, Mine = mine }, Cancellation);

        [Test]
        public async Task Should_ShowAMembersIssue_When_TheTeamIsExpanded() =>
            Assert.That((await DeliveryBoardAsync(Lead)).Titles(), Does.Contain("Viewer's issue"));

        [Test]
        public async Task Should_LeaveOutNonMembers_When_TheBoardIsATeams() =>
            Assert.That((await DeliveryBoardAsync(Lead)).Titles(), Does.Not.Contain("Outsider's issue"));

        [Test]
        public async Task Should_BeBoundedByTheCallersVisibility_When_AMemberWorksElsewhere()
        {
            var board = await DeliveryBoardAsync(Lead);

            Assert.Multiple(() =>
            {
                Assert.That(board.KeysOfKind(BoardCardKind.EXECUTION), Is.EquivalentTo(new[] { "TC-1", "TC-10" }));
                Assert.That(board.ProjectKeys(), Does.Not.Contain("BRDB"));
            });
        }

        [Test]
        public async Task Should_ShowTheReadersProjects_When_AnotherMemberReads() =>
            Assert.That(
                (await DeliveryBoardAsync(Teammate)).KeysOfKind(BoardCardKind.EXECUTION),
                Is.EquivalentTo(new[] { "TC-9", "TC-11" }));

        [Test]
        public async Task Should_HoldEveryMembersDerivedWork_When_TheTeamIsExpanded()
        {
            var board = await DeliveryBoardAsync(Lead);

            Assert.Multiple(() =>
            {
                Assert.That(board.KeysOfKind(BoardCardKind.EXECUTION), Is.EquivalentTo(new[] { "TC-1", "TC-10" }));
                Assert.That(board.KeysOfKind(BoardCardKind.CASE_MAINTENANCE), Is.EqualTo(new[] { "TC-4" }));
                Assert.That(board.KeysOfKind(BoardCardKind.REVIEW), Is.EquivalentTo(new[] { "TC-5", "TS-1", "TS-1" }));
            });
        }

        [Test]
        public async Task Should_AssignEveryCardToAMember_When_TheBoardIsATeams()
        {
            var board = await DeliveryBoardAsync(Lead);

            Assert.That(board, Is.Not.Empty);
            Assert.That(board.AssigneeIds(), Is.All.AnyOf(World.Lead, World.Viewer, World.Teammate));
        }

        [Test]
        public async Task Should_Narrow_When_AProjectIsNamed() =>
            Assert.That(
                (await DeliveryBoardAsync(Lead, World.Project)).KeysOfKind(BoardCardKind.EXECUTION),
                Is.EqualTo(new[] { "TC-1" }));

        [Test]
        public async Task Should_Answer404_When_TheNamedProjectIsUnreachable()
        {
            var response = await RawTeamBoardAsync(World.DeliveryTeam, World.OtherProject);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheTeamIsUnknown()
        {
            var response = await RawTeamBoardAsync(Ids.NewId());

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheTeamIsAnotherCompanys()
        {
            var response = await RawTeamBoardAsync(World.UmbraTeam);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_AnswerAnEmptyBoard_When_TheTeamHasNoMembers() =>
            Assert.That(await TeamBoardAsync(Lead, World.EmptyTeam), Is.Empty);

        [Test]
        public async Task Should_Answer404_When_AnEmptyTeamIsAskedForAnUnreachableProject()
        {
            var response = await RawTeamBoardAsync(World.EmptyTeam, World.OtherProject);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_AnswerAnEmptyBoard_When_TheMembersHaveNoWork() =>
            Assert.That(await TeamBoardAsync(Lead, World.QuietTeam), Is.Empty);

        [Test]
        public async Task Should_Answer400NamingBoth_When_ATeamAndMineAreAsked()
        {
            var response = await RawTeamBoardAsync(World.DeliveryTeam, mine: true);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(response.Content, Does.Contain("teamId").And.Contains("mine=true"));
        }

        [Test]
        public async Task Should_ReadTheTeamBoard_When_TheCallerIsAMember() =>
            Assert.That(await DeliveryBoardAsync(Viewer), Is.Not.Empty);

        [Test]
        public async Task Should_ReadTheTeamBoard_When_TheCallerIsNotOnTheTeam() =>
            Assert.That(await DeliveryBoardAsync(Outsider), Is.Not.Empty);

        [Test]
        public async Task Should_LeaveTheOtherTwoBoardsAsTheyWere_When_ATeamBoardExists()
        {
            var own = await MyWorkAsync(Lead);
            var project = await ProjectBoardAsync(Lead, World.Project);

            Assert.Multiple(() =>
            {
                Assert.That(own.KeysOfKind(BoardCardKind.EXECUTION), Is.EquivalentTo(new[] { "TC-1", "TC-10" }));
                Assert.That(project.KeysOfKind(BoardCardKind.EXECUTION), Is.EqualTo(new[] { "TC-1" }));
            });
        }
    }
}
