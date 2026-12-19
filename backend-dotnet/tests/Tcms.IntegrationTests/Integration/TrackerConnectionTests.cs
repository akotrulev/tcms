using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// Tracker connections: the gate, the credential and the isolation of three tables — the port of the Java
/// <c>TrackerConnectionTest</c>, one nested fixture per nested Java class. The services are reached through
/// <see cref="IntegrationBinding"/>, whose tracker members B3 binds.
/// </summary>
public static class TrackerConnectionTests
{
    private const string Token = "atl-token-EnDsWiThThIs";

    [Category("DotnetOnly")]
    public abstract class TrackerConnectionFixture : DotnetOnlyTest
    {
        protected IntegrationWorld World { get; private set; } = null!;

        [SetUp]
        public async Task SeedTheTwoCompanies() => World = await new IntegrationSeeder(Seed).SeedAsync(Cancellation);
    }

    /// <summary><c>integration:manage</c>, and exactly one default.</summary>
    [TestFixture]
    public sealed class Bindings : TrackerConnectionFixture
    {
        [Test]
        public async Task Should_DifferOnTheKey_When_TheTwoPersonasCreate()
        {
            var lead = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PROBE"), Cancellation);
            var engineer = await IntegrationBinding.CreateBindingAsync(App, World.AsEngineer, World.Banking, TrackerInputs.JiraBinding("PROBE2"), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(lead.Outcome, Is.EqualTo(Answered.Saved), "Test Lead holds integration:manage");
                Assert.That(engineer.Outcome, Is.EqualTo(Answered.Forbidden), "Test Engineer does not, or every gate test here passes without a gate");
            });
        }

        [Test]
        public async Task Should_RefuseTheEngineerTheReadAsWellAsTheWrite_When_TheLeadHasBound()
        {
            var bound = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);

            var listed = await IntegrationBinding.ListBindingsAsync(App, World.AsEngineer, World.Banking, Cancellation);
            var created = await IntegrationBinding.CreateBindingAsync(App, World.AsEngineer, World.Banking, TrackerInputs.JiraBinding("MINE"), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(bound.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(listed.Reading, Is.EqualTo(Reading.Denied), "403, not 404: the caller can see the project");
                Assert.That(created.Outcome, Is.EqualTo(Answered.Forbidden));
            });
        }

        [Test]
        public async Task Should_MakeTheFirstBindingTheDefault_When_ItDidNotAskToBe()
        {
            var saved = await IntegrationBinding.CreateBindingAsync(
                App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY", isDefault: false), Cancellation);

            Assert.That(saved.Outcome, Is.EqualTo(Answered.Saved));
            Assert.That(saved.View.IsDefault, Is.True, "a project with a binding and no default cannot say where a defect is filed");
        }

        [Test]
        public async Task Should_MoveTheDefault_When_ALaterBindingAsksForIt()
        {
            var first = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);
            var second = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.AzureDevOpsBinding(), Cancellation);

            var all = await IntegrationBinding.ListBindingsAsync(App, World.AsLead, World.Banking, Cancellation);

            Assert.That(all.Reading, Is.EqualTo(Reading.Allowed));
            Assert.Multiple(() =>
            {
                Assert.That(
                    all.Value!.Where(binding => binding.IsDefault).Select(binding => binding.Id),
                    Is.EqualTo(new[] { second.View.Id }),
                    "never zero and never two");
                Assert.That(all.Value!.Select(binding => binding.Id), Does.Contain(first.View.Id));
            });
        }

        [Test]
        public async Task Should_RefuseOnIsDefault_When_TheCurrentDefaultIsCleared()
        {
            var bound = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);

            var outcome = await IntegrationBinding.UpdateBindingAsync(
                App, World.AsLead, World.Banking, bound.View.Id, bound.View.LockVersion, new TrackerBindingPatch(null, null, null, false), Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.Invalid));
            Assert.That(outcome.InvalidFields, Does.Contain("isDefault"));
        }

        [Test]
        public async Task Should_PromoteTheOldestRemaining_When_TheDefaultIsDeleted()
        {
            var first = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);
            var promoted = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.AzureDevOpsBinding(), Cancellation);

            var deleted = await IntegrationBinding.DeleteBindingAsync(App, World.AsLead, World.Banking, promoted.View.Id, Cancellation);
            var all = await IntegrationBinding.ListBindingsAsync(App, World.AsLead, World.Banking, Cancellation);

            Assert.That(deleted.Outcome, Is.EqualTo(Answered.Deleted));
            Assert.That(all.Value!.Where(binding => binding.IsDefault).Select(binding => binding.Id), Is.EqualTo(new[] { first.View.Id }));
        }

        [Test]
        public async Task Should_RefuseOnBaseUrlAndStoreNothing_When_TheAddressIsPlainHttp()
        {
            var plain = await IntegrationBinding.CreateBindingAsync(
                App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY", "http://acme.atlassian.net"), Cancellation);

            var all = await IntegrationBinding.ListBindingsAsync(App, World.AsLead, World.Banking, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(plain.Outcome, Is.EqualTo(Answered.Invalid));
                Assert.That(plain.InvalidFields, Does.Contain("baseUrl"), "under per-user credentials this is one token per connected person");
                Assert.That(all.Value, Is.Empty);
            });
        }

        [Test]
        public async Task Should_AnswerDuplicate_When_TheSameTrackerProjectIsBoundTwice()
        {
            var first = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);

            var again = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(first.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(again.Outcome, Is.EqualTo(Answered.Duplicate));
            });
        }

        [Test]
        public async Task Should_AnswerStale_When_TheVersionNamedHasMovedOn()
        {
            var first = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);
            var once = await IntegrationBinding.UpdateBindingAsync(
                App, World.AsLead, World.Banking, first.View.Id, first.View.LockVersion, new TrackerBindingPatch(null, null, "ONCE", null), Cancellation);

            var twice = await IntegrationBinding.UpdateBindingAsync(
                App, World.AsLead, World.Banking, first.View.Id, first.View.LockVersion, new TrackerBindingPatch(null, null, "TWICE", null), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(once.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(twice.Outcome, Is.EqualTo(Answered.Stale), "last write wins would silently discard the other lead's edit");
            });
        }

        [Test]
        public async Task Should_FindNothing_When_TheBindingIsASiblingProjects()
        {
            var bound = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);

            var found = await IntegrationBinding.FindBindingAsync(App, World.AsLead, World.Payments, bound.View.Id, Cancellation);

            Assert.That(found.Reading, Is.EqualTo(Reading.Allowed), "the Lead reaches Payments, so the refusal is about the row");
            Assert.That(found.Value, Is.Null);
        }

        [Test]
        public async Task Should_AnswerNotFound_When_TheProjectIsAnotherClients()
        {
            var outcome = await IntegrationBinding.CreateBindingAsync(App, World.AsOutsider, World.Banking, TrackerInputs.JiraBinding("THEIRS"), Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.NotFound), "404, not 403: no existence oracle");
        }
    }

    /// <summary>The caller's own connections, and nobody else's.</summary>
    [TestFixture]
    public sealed class Identities : TrackerConnectionFixture
    {
        [Test]
        public async Task Should_ListOnlyTheCallersOwn_When_AColleagueHasConnected()
        {
            var connected = await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);

            var own = await IntegrationBinding.ListIdentitiesAsync(App, World.AsEngineer, Cancellation);
            var colleague = await IntegrationBinding.ListIdentitiesAsync(App, World.AsLead, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(connected.Outcome, Is.EqualTo(Answered.Connected));
                Assert.That(own, Has.Count.EqualTo(1));
                Assert.That(colleague, Is.Empty, "row-level security isolates companies, not people; the service is the whole of that boundary");
            });
        }

        [Test]
        public async Task Should_AnswerNotFound_When_TheIdentityIsSomebodyElses()
        {
            var theirs = await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);

            var disconnected = await IntegrationBinding.DisconnectAsync(App, World.AsLead, theirs.View.Id, Cancellation);
            var tested = await IntegrationBinding.TestAsync(App, World.AsLead, theirs.View.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(disconnected.Outcome, Is.EqualTo(Answered.NotFound), "a 403 would disclose that a colleague has connected");
                Assert.That(tested.Outcome, Is.EqualTo(Answered.NotFound));
            });
        }

        [Test]
        public async Task Should_RotateRatherThanAddARow_When_OneHostIsConnectedTwice()
        {
            var first = await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);
            var second = await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);

            var own = await IntegrationBinding.ListIdentitiesAsync(App, World.AsEngineer, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(first.Created, Is.True);
                Assert.That(second.Created, Is.False, "200, not 201: the POST is the rotation");
                Assert.That(own, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_CarryAHintAndNeverTheCredential_When_Connected()
        {
            var connected = await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);

            Assert.That(connected.Outcome, Is.EqualTo(Answered.Connected));
            var names = new ServedJson(connected.Body).Names();
            Assert.Multiple(() =>
            {
                Assert.That(connected.View.SecretHint, Is.EqualTo("…ThIs"));
                Assert.That(names, Does.Not.Contain("secret"));
                Assert.That(names, Does.Not.Contain("refreshToken"));
                Assert.That(names, Does.Not.Contain("userId"));
                Assert.That(connected.Body.Contains(Token, StringComparison.Ordinal), Is.False, "the served view carries the token");
            });
        }

        [Test]
        public async Task Should_StoreCiphertext_When_Connected()
        {
            var connected = await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);

            await using var session = await SqlSession.AppInCompanyAsync(Connections, World.Acme, Cancellation);
            var stored = await session.SingleAsync<string>(
                "SELECT encode(secret, 'escape') FROM tracker_identity WHERE id = @id", Cancellation, ("id", connected.View.Id));

            Assert.That(stored.Contains(Token, StringComparison.Ordinal), Is.False, "this is what a stolen backup contains");
        }

        [Test]
        public async Task Should_RefuseOnAccountId_When_JiraCloudIsGivenNone()
        {
            var outcome = await IntegrationBinding.ConnectAsync(
                App, World.AsEngineer, TrackerInputs.Connection(Token, accountId: null), Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.Invalid));
            Assert.That(outcome.InvalidFields, Does.Contain("accountId"), "its Basic auth pairs the token with the account's email");
        }

        [Test]
        public async Task Should_Refuse_When_TheAuthMethodIsNotPat()
        {
            var outcome = await IntegrationBinding.ConnectWithAuthMethodAsync(
                App, World.AsEngineer, TrackerInputs.Connection(Token), "OAUTH", Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.Invalid), "not quietly stored as a PAT");
        }
    }

    /// <summary>A name and a state per bound host, and nothing else.</summary>
    [TestFixture]
    public sealed class ConnectedMembers : TrackerConnectionFixture
    {
        [Test]
        public async Task Should_CarryAClosedSetOfKeys_When_AMemberIsConnected()
        {
            await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);
            await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);

            var members = await IntegrationBinding.ConnectedMembersAsync(App, World.AsLead, World.Banking, Cancellation);

            Assert.That(members.Reading, Is.EqualTo(Reading.Allowed));
            var served = new ServedJson(members.Value!.Served);
            Assert.Multiple(() =>
            {
                Assert.That(served.ItemNames(), Is.EquivalentTo(new[] { "user", "hosts" }));
                Assert.That(
                    served.NestedItemNames("hosts"),
                    Is.EquivalentTo(new[] { "provider", "baseUrl", "state" }),
                    "the identity view's hint, account, expiry and last error must never arrive here");
            });
        }

        [Test]
        public async Task Should_ListEveryProjectMember_When_OnlyOneHasConnected()
        {
            await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);
            await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);

            var members = await IntegrationBinding.ConnectedMembersAsync(App, World.AsLead, World.Banking, Cancellation);

            Assert.That(members.Reading, Is.EqualTo(Reading.Allowed));
            var rows = members.Value!.Rows;
            Assert.Multiple(() =>
            {
                Assert.That(
                    rows.Select(row => row.User.Id),
                    Is.EquivalentTo(new[] { World.Lead, World.Engineer, World.Viewer }),
                    "an absent name would read as \"not on this project\"");
                Assert.That(rows.Select(row => row.Hosts.Count), Is.All.EqualTo(1));
                Assert.That(
                    rows.Single(row => row.User.Id == World.Engineer).Hosts.Select(host => host.State),
                    Is.EqualTo(new[] { TrackerConnectionState.CONNECTED }));
                Assert.That(
                    rows.Single(row => row.User.Id == World.Lead).Hosts.Select(host => host.State),
                    Is.EqualTo(new[] { TrackerConnectionState.NOT_CONNECTED }));
            });
        }

        [Test]
        public async Task Should_ReportOnlyTheBoundHosts_When_AMemberIsConnectedElsewhere()
        {
            await IntegrationBinding.ConnectAsync(
                App, World.AsEngineer, TrackerInputs.Connection(Token, "https://other.atlassian.net"), Cancellation);
            await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);

            var members = await IntegrationBinding.ConnectedMembersAsync(App, World.AsLead, World.Banking, Cancellation);

            var rows = members.Value!.Rows;
            Assert.Multiple(() =>
            {
                Assert.That(rows.SelectMany(row => row.Hosts).Select(host => host.BaseUrl).Distinct(), Is.EqualTo(new[] { TrackerInputs.Jira }));
                Assert.That(
                    rows.Single(row => row.User.Id == World.Engineer).Hosts.Select(host => host.State),
                    Is.EqualTo(new[] { TrackerConnectionState.NOT_CONNECTED }));
            });
        }

        [Test]
        public async Task Should_ListMembersWithNoHosts_When_TheProjectHasNoBinding()
        {
            var members = await IntegrationBinding.ConnectedMembersAsync(App, World.AsLead, World.Banking, Cancellation);

            var rows = members.Value!.Rows;
            Assert.Multiple(() =>
            {
                Assert.That(rows, Is.Not.Empty);
                Assert.That(rows.SelectMany(row => row.Hosts), Is.Empty);
            });
        }

        [Test]
        public async Task Should_BeDenied_When_TheCallerLacksIntegrationManage()
        {
            var members = await IntegrationBinding.ConnectedMembersAsync(App, World.AsEngineer, World.Banking, Cancellation);

            Assert.That(members.Reading, Is.EqualTo(Reading.Denied));
        }
    }

    /// <summary>Row-level security on the three tables, in both spellings of "no company".</summary>
    [TestFixture]
    public sealed class Isolation : TrackerConnectionFixture
    {
        [Test]
        public async Task Should_SeeNothing_When_TheSessionHasNoCompany()
        {
            var bound = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);
            var connected = await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);
            await Seed.TrackerIssueCreationAsync(
                World.Acme,
                World.Banking,
                new TrackerIssueCreationRow(bound.View.Id, World.Engineer, "10042", "PAY-991", $"{TrackerInputs.Jira}/browse/PAY-991", "seeded"),
                Cancellation);

            await using var owned = await Connections.OpenAppInCompanyAsync(World.Acme, Cancellation);
            await using var fresh = await Connections.OpenAppAsync(Cancellation);
            await using var recycled = await Connections.OpenAppRecycledAfterCompanyAsync(World.Acme, Cancellation);
            var inCompany = new[]
            {
                await TenancyProbe.CountRowsAsync(owned, "tracker_binding", Cancellation),
                await TenancyProbe.CountRowsAsync(owned, "tracker_identity", Cancellation),
                await TenancyProbe.CountRowsAsync(owned, "tracker_issue_creation", Cancellation),
            };
            var neverSet = new[]
            {
                await TenancyProbe.CountRowsAsync(fresh, "tracker_binding", Cancellation),
                await TenancyProbe.CountRowsAsync(fresh, "tracker_identity", Cancellation),
                await TenancyProbe.CountRowsAsync(fresh, "tracker_issue_creation", Cancellation),
            };
            var reset = new[]
            {
                await TenancyProbe.CountRowsAsync(recycled, "tracker_binding", Cancellation),
                await TenancyProbe.CountRowsAsync(recycled, "tracker_identity", Cancellation),
                await TenancyProbe.CountRowsAsync(recycled, "tracker_issue_creation", Cancellation),
            };

            Assert.Multiple(() =>
            {
                Assert.That(connected.Outcome, Is.EqualTo(Answered.Connected));
                Assert.That(inCompany, Is.EqualTo(new long[] { 1, 1, 1 }), "the rows the two counts below must not see");
                Assert.That(neverSet, Is.EqualTo(new long[] { 0, 0, 0 }), "app.current_company never set");
                Assert.That(reset, Is.EqualTo(new long[] { 0, 0, 0 }), "app.current_company reset to '', as on a recycled connection");
            });
        }

        [Test]
        public async Task Should_KeepOneClientsBindingsFromAnother_When_BothBindTheSameProject()
        {
            var acme = await IntegrationBinding.CreateBindingAsync(App, World.AsLead, World.Banking, TrackerInputs.JiraBinding("PAY"), Cancellation);
            var umbra = await IntegrationBinding.CreateBindingAsync(App, World.AsOutsider, World.UmbraBanking, TrackerInputs.JiraBinding("PAY"), Cancellation);

            await using var acmeSession = await Connections.OpenAppInCompanyAsync(World.Acme, Cancellation);
            await using var umbraSession = await Connections.OpenAppInCompanyAsync(World.Umbra, Cancellation);
            var acmeSees = await TenancyProbe.CountRowsAsync(acmeSession, "tracker_binding", Cancellation);
            var umbraSees = await TenancyProbe.CountRowsAsync(umbraSession, "tracker_binding", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(acme.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(umbra.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(acmeSees, Is.EqualTo(1));
                Assert.That(umbraSees, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_HoldOneRowPerCompany_When_OnePersonConnectsTheSameHostInTwo()
        {
            var inUmbra = new ServiceCaller(World.Umbra, World.Engineer);
            await IntegrationBinding.ConnectAsync(App, World.AsEngineer, TrackerInputs.Connection(Token), Cancellation);
            await IntegrationBinding.ConnectAsync(App, inUmbra, TrackerInputs.Connection(Token), Cancellation);

            var acme = await IntegrationBinding.ListIdentitiesAsync(App, World.AsEngineer, Cancellation);
            var umbra = await IntegrationBinding.ListIdentitiesAsync(App, inUmbra, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(acme, Has.Count.EqualTo(1));
                Assert.That(umbra, Has.Count.EqualTo(1));
            });
        }
    }
}
