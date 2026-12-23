using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// The four values on an issue, set and confirmed by hand: AC4 (API half), AC5 (API writes), AC6, AC7, AC15's issue half and AC19
/// (hand edits and confirm) of <c>docs/specs/2026-12-20-issue-sorting-design.md</c>, with the cases of
/// <c>docs/test-cases/040-issue-sorting.md</c>.
/// </summary>
public static class IssueValuesByHandTests
{
    private static readonly SortingField[] AllFour = [SortingField.AREA, SortingField.AUDIENCE, SortingField.STACK, SortingField.SUMMARY];

    [TestFixture]
    public sealed class ByHand : HandTest
    {
        [Test, Category("AC4"), Category("TP-007")]
        public async Task Should_SaveAreaAndAudienceAsConfirmed_When_AMemberCreatesWithThemAndAiIsOff()
        {
            var created = await FileAsync(NewTask().With("areaId", World.Payments).With("audienceId", World.Internal));

            var issue = await ReadAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Area?.Name, Is.EqualTo("Payments"));
                Assert.That(issue.Audience?.Name, Is.EqualTo("Internal"));
                Assert.That(issue.Suggested, Is.Empty);
                Assert.That(issue.SortingPending, Is.True, "a create asks for sorting; with AI off only the job is not enqueued");
            });
        }

        [Test, Category("AC4"), Category("TP-007")]
        public async Task Should_AddAndThenChangeAllFourByHand_When_AiIsOff()
        {
            var created = await FileAsync(NewTask().With("areaId", World.Payments).With("audienceId", World.Internal));
            await EditAsync(
                World.MilaSession,
                created.Key,
                new CaseBody().With("summary", "Refunds work for part of an order").With("stackId", World.ApiStack));

            await EditAsync(
                World.MilaSession,
                created.Key,
                new CaseBody()
                    .With("areaId", World.Checkout)
                    .With("audienceId", World.OperatorFacing)
                    .With("stackId", World.Web)
                    .With("summary", "Operators can refund part of an order again"));
            var issue = await ReadAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Area?.Name, Is.EqualTo("Checkout"));
                Assert.That(issue.Audience?.Name, Is.EqualTo("Operator facing"));
                Assert.That(issue.Stack?.Name, Is.EqualTo("Web"));
                Assert.That(issue.Summary, Is.EqualTo("Operators can refund part of an order again"));
                Assert.That(issue.Suggested, Is.Empty);
                Assert.That(issue.SortingPending, Is.True, "a create asks for sorting; with AI off only the job is not enqueued");
            });
        }

        [Test, Category("AC5"), Category("TP-009"), Category("TC-SORT-008")]
        public async Task Should_SaveAndCorrectTheValues_When_AnAssistantWritesThem()
        {
            var created = await FileAsync();
            await EditAsync(
                World.MilaAssistant,
                created.Key,
                new CaseBody()
                    .With("areaId", World.Payments)
                    .With("audienceId", World.Internal)
                    .With("summary", "Refunds work for part of an order"));

            await EditAsync(World.MilaAssistant, created.Key, new CaseBody().With("audienceId", World.OperatorFacing));
            var issue = await ReadAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Area?.Name, Is.EqualTo("Payments"));
                Assert.That(issue.Audience?.Name, Is.EqualTo("Operator facing"));
                Assert.That(issue.Summary, Is.EqualTo("Refunds work for part of an order"));
            });
        }

        [Test, Category("AC5"), Category("TP-010"), Category("TC-SORT-052")]
        public async Task Should_RefuseAndChangeNothing_When_APersonOutsideTheProjectWrites()
        {
            var created = await FileAsync(NewTask().With("areaId", World.Payments));

            var response = await Api.Issues(World.ZedSession).UpdateRawAsync(
                created.Key, new CaseBody().With("areaId", World.Checkout).With("summary", "Zed was here"), Cancellation);
            var issue = await ReadAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
                Assert.That(issue.Area?.Name, Is.EqualTo("Payments"));
                Assert.That(issue.Summary, Is.Null);
            });
        }

        [Test, Category("AC5"), Category("TP-084"), Category("TC-SORT-075")]
        public async Task Should_SaveTheSummary_When_ItHas200Characters()
        {
            var created = await FileAsync();
            var summary = new string('x', 200);

            await EditAsync(World.MilaSession, created.Key, new CaseBody().With("summary", summary));
            var issue = await ReadAsync(created.Key);

            Assert.That(issue.Summary, Is.EqualTo(summary));
        }

        [TestCase(201, "x", TestName = "Should_RefuseTheSummary_When_ItHas201Characters")]
        [TestCase(1, "line one\nline two", TestName = "Should_RefuseTheSummary_When_ItHasALineBreak")]
        [Category("AC5"), Category("TP-084"), Category("TC-SORT-075")]
        public async Task Should_RefuseTheSummary(int repeat, string unit)
        {
            var created = await FileAsync();
            var summary = string.Concat(Enumerable.Repeat(unit, repeat));

            var response = await Api.Issues(World.MilaSession).UpdateRawAsync(
                created.Key, new CaseBody().With("summary", summary), Cancellation);
            var issue = await ReadAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "summary" }));
                Assert.That(issue.Summary, Is.Null);
            });
        }

        [Test, Category("AC6"), Category("TP-011"), Category("TC-SORT-044")]
        public async Task Should_ConfirmOnlyTheSentField_When_APersonResendsTheSameValue()
        {
            var created = await FileAsync();
            await SuggestAllFourAsync(created.Key);

            var issue = await EditAsync(World.MilaSession, created.Key, new CaseBody().With("audienceId", World.Internal));

            Assert.Multiple(() =>
            {
                Assert.That(issue.Audience?.Name, Is.EqualTo("Internal"));
                Assert.That(
                    issue.Suggested, Is.EquivalentTo(new[] { SortingField.AREA, SortingField.STACK, SortingField.SUMMARY }));
            });
        }

        [Test, Category("AC6"), Category("TP-012"), Category("TC-SORT-044")]
        public async Task Should_MarkEveryWrittenFieldSuggested_When_AnAssistantWrites()
        {
            var created = await FileAsync();

            await SuggestAllFourAsync(created.Key);
            var issue = await ReadAsync(created.Key);

            Assert.That(issue.Suggested, Is.EquivalentTo(AllFour));
        }

        [Test, Category("AC6"), Category("TP-012"), Category("TC-SORT-044")]
        public async Task Should_MarkAreaAndAudienceSuggested_When_AnAssistantCreatesWithThem()
        {
            var created = await FileAsync(
                NewTask().With("areaId", World.Payments).With("audienceId", World.Internal), World.MilaAssistant);

            var issue = await ReadAsync(created.Key);

            Assert.That(issue.Suggested, Is.EquivalentTo(new[] { SortingField.AREA, SortingField.AUDIENCE }));
        }

        [Test, Category("AC6"), Category("TP-012"), Category("TC-SORT-044")]
        public async Task Should_MarkTheSummarySuggested_When_ACiTokenWritesIt()
        {
            var created = await FileAsync();

            var issue = await EditAsync(World.CiToken, created.Key, new CaseBody().With("summary", "Refunds work for part of an order"));

            Assert.That(issue.Suggested, Is.EquivalentTo(new[] { SortingField.SUMMARY }));
        }

        [Test, Category("AC6"), Category("TP-012"), Category("TC-SORT-045")]
        public async Task Should_TurnAConfirmedValueBackToSuggested_When_AnAssistantEditsIt()
        {
            var created = await FileAsync(
                NewTask()
                    .With("areaId", World.Payments)
                    .With("audienceId", World.CustomerFacing)
                    .With("stackId", World.Web)
                    .With("summary", "Refunds work for part of an order"));

            var issue = await EditAsync(World.MilaAssistant, created.Key, new CaseBody().With("audienceId", World.Internal));

            Assert.Multiple(() =>
            {
                Assert.That(issue.Audience?.Name, Is.EqualTo("Internal"));
                Assert.That(issue.Suggested, Is.EquivalentTo(new[] { SortingField.AUDIENCE }));
            });
        }

        [Test, Category("AC6"), Category("TP-013"), Category("TC-SORT-046")]
        public async Task Should_StoreConfirmedEmpty_When_APersonClearsTheValues()
        {
            var created = await FileAsync();
            await SuggestAllFourAsync(created.Key);

            var issue = await EditAsync(
                World.MilaSession,
                created.Key,
                new CaseBody().With("areaId", null).With("audienceId", null).With("stackId", null).With("summary", null));
            var marks = await MarksAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Area, Is.Null);
                Assert.That(issue.Audience, Is.Null);
                Assert.That(issue.Stack, Is.Null);
                Assert.That(issue.Summary, Is.Null);
                Assert.That(issue.Suggested, Is.Empty);
                Assert.That(marks, Is.EqualTo("t t t t"), "area, audience, stack, summary confirmed");
            });
        }

        [Test, Category("AC6"), Category("TP-013"), Category("TC-SORT-046")]
        public async Task Should_StoreUnconfirmedEmpty_When_AnAssistantClearsTheValues()
        {
            var created = await FileAsync(
                NewTask()
                    .With("areaId", World.Payments)
                    .With("audienceId", World.Internal)
                    .With("stackId", World.Web)
                    .With("summary", "Refunds work for part of an order"));

            var issue = await EditAsync(
                World.MilaAssistant,
                created.Key,
                new CaseBody().With("areaId", null).With("audienceId", null).With("stackId", null).With("summary", null));
            var marks = await MarksAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Summary, Is.Null);
                Assert.That(issue.Suggested, Is.Empty);
                Assert.That(marks, Is.EqualTo("f f f f"), "area, audience, stack, summary confirmed");
            });
        }

        [TestCase("Mila", TestName = "Should_ConfirmWhatIsSuggestedAndChangeNoValue_When_AMemberConfirms")]
        [TestCase("Mara", TestName = "Should_ConfirmWhatIsSuggestedAndChangeNoValue_When_AManagerConfirms")]
        [Category("AC7"), Category("TP-015"), Category("TC-SORT-047"), Category("TC-SORT-048")]
        public async Task Should_ConfirmWhatIsSuggestedAndChangeNoValue(string person)
        {
            var created = await FileAsync(NewTask().With("audienceId", World.Internal));
            await EditAsync(
                World.MilaAssistant, created.Key, new CaseBody().With("areaId", World.Payments).With("stackId", World.Web));
            var session = new Dictionary<string, string> { ["Mila"] = World.MilaSession, ["Mara"] = World.MaraSession }[person];

            var issue = await ConfirmAsync(session, created.Key);
            var marks = await MarksAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Area?.Name, Is.EqualTo("Payments"));
                Assert.That(issue.Audience?.Name, Is.EqualTo("Internal"));
                Assert.That(issue.Stack?.Name, Is.EqualTo("Web"));
                Assert.That(issue.Summary, Is.Null);
                Assert.That(issue.Suggested, Is.Empty);
                Assert.That(marks, Is.EqualTo("t t t f"), "an empty summary is not confirmed by Confirm");
            });
        }

        [Test, Category("AC7"), Category("TP-015"), Category("TC-SORT-047")]
        public async Task Should_AnswerTheSameIssue_When_ConfirmIsRepeated()
        {
            var created = await FileAsync();
            await SuggestAllFourAsync(created.Key);
            await ConfirmAsync(World.MilaSession, created.Key);

            var issue = await ConfirmAsync(World.MilaSession, created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Area?.Name, Is.EqualTo("Payments"));
                Assert.That(issue.Summary, Is.EqualTo("Refunds work for part of an order"));
                Assert.That(issue.Suggested, Is.Empty);
            });
        }

        [TestCase("assistant", TestName = "Should_RefuseConfirm_When_TheTokenIsAnAssistants")]
        [TestCase("ci", TestName = "Should_RefuseConfirm_When_TheTokenIsACiCredential")]
        [Category("AC7"), Category("TP-016"), Category("TC-SORT-048")]
        public async Task Should_RefuseConfirm_When_ATokenAsks(string kind)
        {
            var created = await FileAsync();
            await SuggestAllFourAsync(created.Key);
            var token = new Dictionary<string, string> { ["assistant"] = World.MilaAssistant, ["ci"] = World.CiToken }[kind];

            var response = await new HandSortingClient(Api, token).ConfirmRawAsync(created.Key, Cancellation);
            var issue = await ReadAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
                Assert.That(issue.Suggested, Is.EquivalentTo(AllFour));
            });
        }

        [Test, Category("AC15"), Category("TP-060"), Category("TC-SORT-034")]
        public async Task Should_HoldOnlyTheSecondAreaAndAudience_When_EachIsWrittenTwice()
        {
            var created = await FileAsync();
            await EditAsync(
                World.MilaSession, created.Key, new CaseBody().With("areaId", World.Payments).With("audienceId", World.Internal));

            await EditAsync(
                World.MilaSession,
                created.Key,
                new CaseBody().With("areaId", World.Checkout).With("audienceId", World.CustomerFacing));
            var issue = await ReadAsync(created.Key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.Area?.Id, Is.EqualTo(World.Checkout));
                Assert.That(issue.Audience?.Id, Is.EqualTo(World.CustomerFacing));
            });
        }

        [Test, Category("AC19"), Category("TP-068"), Category("TC-SORT-059")]
        public async Task Should_NameThePersonAndTheChangedField_When_HistoryShowsAHandEdit()
        {
            var created = await FileAsync();
            await EditAsync(World.MilaSession, created.Key, new CaseBody().With("audienceId", World.Internal));

            var rows = await HistoryAsync("issue.updated");

            Assert.That(rows, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(rows[0].ActorUserId, Is.EqualTo(World.Mila));
                Assert.That(rows[0].ActorTokenId, Is.Null);
                Assert.That(rows[0].Changes, Does.Contain("audience").IgnoreCase);
            });
        }

        [Test, Category("AC19"), Category("TP-068"), Category("TC-SORT-059")]
        public async Task Should_RecordSortingConfirmedByThePerson_When_TheyConfirm()
        {
            var created = await FileAsync();
            await SuggestAllFourAsync(created.Key);
            await ConfirmAsync(World.MilaSession, created.Key);

            var rows = await HistoryAsync("issue.sorting_confirmed");

            Assert.That(rows, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(rows[0].ActorUserId, Is.EqualTo(World.Mila));
                Assert.That(rows[0].ActorTokenId, Is.Null);
            });
        }
    }

    /// <summary>The server agent's own credential, which only an AI host hands out: it cannot confirm (TP-016).</summary>
    [TestFixture]
    public sealed class ServerAgentToken : AssistTest
    {
        [Test, Category("AC7"), Category("TP-016"), Category("TC-SORT-048")]
        public async Task Should_RefuseConfirm_When_TheTokenIsTheServerAgents()
        {
            var agent = await AgentCredentialAsync();
            var session = await SessionAsync(World.Milo);
            var issues = Ai.Issues(session);
            var type = await issues.TypeIdAsync(World.Alpha, "Task", Cancellation);
            var created = await issues.CreateAsync(
                new CaseBody().With("projectId", World.Alpha).With("typeId", type).With("title", "Refunds fail"), Cancellation);
            var bot = await AssistantAsync(World.Milo, World.Alpha);
            await Ai.Issues(bot.Secret).UpdateAsync(
                created.Key, new CaseBody().With("summary", "Refunds work for part of an order"), Cancellation);

            var response = await new HandSortingClient(Ai, agent).ConfirmRawAsync(created.Key, Cancellation);
            var issue = await issues.GetAsync(created.Key, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
                Assert.That(issue.Suggested, Is.EquivalentTo(new[] { SortingField.SUMMARY }));
            });
        }
    }

    /// <summary>A stack that automation sets, from the repository of a merged pull request, is never confirmed (TP-014).</summary>
    [TestFixture]
    public sealed class AutomationStack : PullRequestTest
    {
        [Test, Category("AC6"), Category("TP-014"), Category("TC-SORT-044")]
        public async Task Should_LeaveTheStackSuggested_When_AMergedPullRequestSetsIt()
        {
            var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Fix login");
            var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api", World.Yard.Backend.Id);

            await Flow.DeliverAsync(hook, hook.Merged(401, $"{key} Fix login", 1));
            var issue = await Flow.ReadAsync(key);

            Assert.Multiple(() =>
            {
                Assert.That(issue.StackId, Is.EqualTo(World.Yard.Backend.Id));
                Assert.That(issue.Suggested, Is.EquivalentTo(new[] { SortingField.STACK }));
            });
        }
    }
}
