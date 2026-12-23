using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The base of the fixtures that test the HTTP surface, against the in-process host. Each test gets its own
/// <see cref="ApiClient"/>, so its requests share one trace id; <see cref="Seed"/> writes to the fixture's database (the
/// run's, or its own under <see cref="OwnDatabaseAttribute"/>) as <c>tcms_owner</c>.
/// </summary>
public abstract class ApiTest : ILeasesDatabase
{
    private readonly DatabaseLease lease = new();
    private ApiClient? api;

    DatabaseLease ILeasesDatabase.Lease => lease;

    protected static IIdGenerator Ids { get; } = new UuidV7IdGenerator(TimeProvider.System);

    protected static CancellationToken Cancellation => TestContext.CurrentContext.CancellationToken;

    protected static IntegrationSuite Suite => SuiteSetup.Current;

    protected static Seed Seed => new(Suite.OwnerConnectionString, Ids);

    /// <summary>Federated-identity rows as <c>tcms_owner</c> on the target's database.</summary>
    protected static FederationProbe Federation => new(Suite.OwnerConnectionString);

    /// <summary>
    /// A session for <paramref name="userId"/> in <paramref name="companyId"/>, signed as the target signs one at its
    /// current <c>pv</c> — what the Java tests' <c>SessionTokens.issue</c> handed them, with no sign-in in between.
    /// </summary>
    protected static async Task<string> IssuedSessionAsync(Guid userId, Guid companyId)
    {
        var now = TargetNow;
        return SessionTokenForger.Sign(
            Suite.SessionSigningKey(),
            new SessionClaims(
                SessionTokenForger.Issuer,
                userId,
                companyId,
                await Identity.PermissionVersionAsync(userId, Cancellation),
                Ids.NewId(),
                now,
                now.AddHours(1)));
    }

    /// <summary>Membership, invitation, grant and audit rows as <c>tcms_owner</c> on the target's database (plan 026 Q3).</summary>
    protected static AccessProbe Access => new(Suite.OwnerConnectionString);

    /// <summary>Project rows as <c>tcms_owner</c> on the target's database (plan 026 Q5).</summary>
    protected static ProjectProbe ProjectRows => new(Suite.OwnerConnectionString);

    /// <summary>Review rows, their outbox occurrences and their plans' columns, as <c>tcms_owner</c> on the target's database (plan 026 Q6).</summary>
    protected static ReviewProbe ReviewRows => new(Suite.OwnerConnectionString);

    /// <summary>Suite rows, their versions, attachments and audit rows, as <c>tcms_owner</c> on the target's database (plan 027 Q1).</summary>
    protected static SuiteProbe SuiteRows => new(Suite.OwnerConnectionString);

    /// <summary>Case rows as <c>tcms_owner</c> on the target's database, read with the company set (plan 027 Q2).</summary>
    protected static CaseProbe CaseRows => new(Suite.OwnerConnectionString);

    /// <summary>Case rows, versions, steps, tags, classification and audit rows a case write left, as <c>tcms_owner</c> with the company set (plan 027 Q3).</summary>
    protected static CaseWriteProbe CaseWrites => new(Suite.OwnerConnectionString);

    /// <summary>Plan rows, their scope lines, versions and audit rows, as <c>tcms_owner</c> with the company set (plan 028 Q1).</summary>
    protected static PlanProbe PlanRows => new(Suite.OwnerConnectionString);

    /// <summary>Run and execution rows and their audit rows, as <c>tcms_owner</c> with the company set (plan 028 Q2).</summary>
    protected static RunProbe RunRows => new(Suite.OwnerConnectionString);

    /// <summary>Ingestion jobs, mappings and what an ingestion wrote, as <c>tcms_owner</c> with the company set (plan 028 Q5).</summary>
    protected static IngestionProbe IngestionRows => new(Suite.OwnerConnectionString);

    /// <summary>Run schedules and the runs they made, as <c>tcms_owner</c> with the company set (plan 028 Q5).</summary>
    protected static ScheduleProbe ScheduleRows => new(Suite.OwnerConnectionString);

    /// <summary>Documentation pages, blocks, versions, links and page attachments, as <c>tcms_owner</c> with the company set (plan 029 Q1).</summary>
    protected static DocumentationProbe DocRows => new(Suite.OwnerConnectionString);

    /// <summary>Tracker rows and the outbox rows the tracker records, as <c>tcms_owner</c> with the company set (plan 030 Q1).</summary>
    protected static TrackerProbe TrackerRows => new(Suite.OwnerConnectionString);

    /// <summary>Identity rows as <c>tcms_owner</c> on the target's database.</summary>
    protected static IdentityProbe Identity => new(Suite.OwnerConnectionString);

    /// <summary>Instance-wide identity counts and the permission catalogue, past every policy (plan 032 Q1).</summary>
    protected static CrmProbe CrmRows => new(Suite.SuperuserConnectionString);

    /// <summary>The target's clock: what "now" means to the server under test.</summary>
    protected static DateTimeOffset TargetNow => Suite.Now();

    /// <summary>A fresh address nobody holds, so no limit counted in an earlier run carries over.</summary>
    protected static string NewAddress(string label) => $"{label}-{Ids.NewId():N}@example.test";

    protected ApiClient Api => api ?? throw new InvalidOperationException("The test's client is not open; OpenTheClient has not run.");

    /// <summary>A client over the host's in-memory handler.</summary>
    protected static ApiClient NewClient() => ApiClient.ForHost(Suite.App);

    /// <summary>Before every derived one-time setup: NUnit runs a base class's first.</summary>
    [OneTimeSetUp]
    public Task TakeTheDatabaseAsync() => lease.TakeForAsync(this, Cancellation);

    /// <summary>After every derived one-time teardown: NUnit runs a base class's last.</summary>
    [OneTimeTearDown]
    public void GiveTheDatabaseBack() => lease.GiveBack();

    [SetUp]
    public void OpenTheClient()
    {
        api = NewClient();
    }

    [TearDown]
    public void CloseTheClient()
    {
        api?.Dispose();
    }
}
