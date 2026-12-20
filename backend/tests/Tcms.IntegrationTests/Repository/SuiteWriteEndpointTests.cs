using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>POST</c>, <c>PATCH</c> and <c>DELETE</c> on <c>/projects/{projectId}/suites</c> and <c>PUT …/status</c> — the writes that
/// make a provisioned company usable. Ported from
/// <c>backend/src/test/java/com/tcms/repository/SuiteWriteEndpointTest.java</c>, split by what it asserts over the partial
/// files of this class.
/// </summary>
/// <remarks>
/// <para>
/// What the Java class caught: a delete gated on the wrong permission (~~two keys, <c>suite:manage</c> writes and
/// <c>suite:delete</c> removes~~ → one since 034, <c>project:contribute</c>); a delete that cascades into
/// somebody's cases instead of refusing with the count; a key burned by a rejected payload (the counter only moves
/// forward); a created suite with no version 1; a reorder of conditions that re-creates the attachment rows and so
/// discards every case's opt-out.
/// </para>
/// <para>
/// Each test has its own Acme (Online Banking, Mobile App, Internal Tools) and Umbra (Online Banking), so a key counter is
/// the one the test reads: Acme's suite counter stands at 4 behind the seeded <c>TS-1</c>…<c>TS-3</c> and Umbra's at 2. Personas: a
/// Manager on Banking and Mobile, a Member and an Automation Service on Banking, a company member with no grant and Umbra's Member.
/// Banking holds Payments, Refunds (two live cases) and Spare, plus one suite in each lifecycle status for the ladder.
/// </para>
/// <para>
/// Not ported: <c>NEST_PARENT</c> and <c>NEST_CHILD</c>, which the Java fixture declared and no test read.
/// </para>
/// </remarks>
[TestFixture]
public sealed partial class SuiteWriteEndpointTests : ApiTest
{
    private const string RefusedCondition = "That condition is not one this project offers.";

    private Guid acme;
    private Guid umbra;
    private Guid banking;
    private Guid mobile;
    private Guid locked;
    private Guid umbraBanking;
    private Guid payments;
    private Guid refunds;
    private Guid spare;
    private Guid drafted;
    private Guid reviewing;
    private Guid signedOff;
    private Guid retired;
    private Guid mobileSpare;
    private Guid lockedSuite;
    private Guid umbraSuite;
    private Guid login;
    private Guid cleanup;
    private Guid retiredCondition;
    private Guid siblingCondition;
    private IReadOnlyList<Guid> refundCases = [];
    private Guid siblingCase;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string reader = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    private SuiteClient leadSuites => Api.Suites(lead);

    private SuiteClient engineerSuites => Api.Suites(engineer);

    private SuiteClient readerSuites => Api.Suites(reader);

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        umbra = await Seed.NamedCompanyAsync("Umbra", Cancellation);
        banking = await Seed.NamedProjectAsync(acme, "WAOLB", "Online Banking", Cancellation);
        mobile = await Seed.NamedProjectAsync(acme, "WAMOB", "Mobile App", Cancellation);
        locked = await Seed.NamedProjectAsync(acme, "WALCK", "Internal Tools", Cancellation);
        umbraBanking = await Seed.NamedProjectAsync(umbra, "WUOLB", "Online Banking", Cancellation);
        await Seed.CompanyDefaultsAsync(acme, Cancellation);
        await Seed.CompanyDefaultsAsync(umbra, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, banking, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, mobile, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, locked, Cancellation);
        await Seed.ProjectDefaultsAsync(umbra, umbraBanking, Cancellation);

        var leadId = await Seed.ActiveMemberAsync(acme, "sw-lead", "L. Lead of Acme", Cancellation);
        var engineerId = await Seed.ActiveMemberAsync(acme, "sw-engineer", "E. Engineer", Cancellation);
        var readerId = await Seed.ActiveMemberAsync(acme, "sw-reader", "R. Reader", Cancellation);
        var noGrantId = await Seed.ActiveMemberAsync(acme, "sw-nogrant", "N. Grant", Cancellation);
        var outsiderId = await Seed.ActiveMemberAsync(umbra, "sw-outsider", "O. Outsider", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, leadId, banking, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, leadId, mobile, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Member, engineerId, banking, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.AutomationService, readerId, banking, Cancellation); // 034: was Viewer. Automation Service: the only project grant left that reads without contributing.
        await Seed.ProjectGrantAsync(umbra, RoleIds.Member, outsiderId, umbraBanking, Cancellation);

        payments = await Seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Payments", "DRAFT"), Cancellation);
        refunds = await Seed.SuiteAsync(acme, banking, new SuiteRow("TS-2", 2, "Refunds", "DRAFT"), Cancellation);
        spare = await Seed.SuiteAsync(acme, banking, new SuiteRow("TS-3", 3, "Spare", "DRAFT"), Cancellation);
        drafted = await Seed.SuiteAsync(acme, banking, new SuiteRow("TS-94", 94, "Drafted", "DRAFT"), Cancellation);
        reviewing = await Seed.SuiteAsync(acme, banking, new SuiteRow("TS-95", 95, "Reviewing", "IN_REVIEW"), Cancellation);
        signedOff = await Seed.SuiteAsync(acme, banking, new SuiteRow("TS-96", 96, "Signed off", "APPROVED"), Cancellation);
        retired = await Seed.SuiteAsync(acme, banking, new SuiteRow("TS-97", 97, "Retired", "DEPRECATED"), Cancellation);
        mobileSpare = await Seed.SuiteAsync(acme, mobile, new SuiteRow("TS-90", 90, "Mobile spare", "DRAFT"), Cancellation);
        lockedSuite = await Seed.SuiteAsync(acme, locked, new SuiteRow("TS-91", 91, "Internal", "DRAFT"), Cancellation);
        var mobileHolder = await Seed.SuiteAsync(acme, mobile, new SuiteRow("TS-89", 89, "Mobile holder", "DRAFT"), Cancellation);
        umbraSuite = await Seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "DRAFT"), Cancellation);
        refundCases = await Seed.SuiteCasesAsync(acme, banking, refunds, "sw-ref", 2, 0, Cancellation);
        siblingCase = (await Seed.SuiteCasesAsync(acme, mobile, mobileHolder, "sw-mob", 1, 0, Cancellation))[0];
        await Seed.SuiteKeyCounterAsync(acme, 4, Cancellation);
        await Seed.SuiteKeyCounterAsync(umbra, 2, Cancellation);

        login = await Seed.LibraryConditionAsync(
            acme, banking, "Log in as standard user", "BOTH", """["Open the application", "Enter valid credentials"]""", false, Cancellation);
        cleanup = await Seed.LibraryConditionAsync(
            acme, banking, "Reset the test payment data", "BOTH", """["Void every pending charge"]""", false, Cancellation);
        retiredCondition = await Seed.LibraryConditionAsync(
            acme, banking, "Log in as the old admin", "BOTH", """["Open the legacy console"]""", true, Cancellation);
        siblingCondition = await Seed.LibraryConditionAsync(
            acme, mobile, "Install the beta build", "BOTH", """["Sideload the APK"]""", false, Cancellation);

        lead = await IssuedSessionAsync(leadId, acme);
        engineer = await IssuedSessionAsync(engineerId, acme);
        reader = await IssuedSessionAsync(readerId, acme);
        noGrant = await IssuedSessionAsync(noGrantId, acme);
        outsider = await IssuedSessionAsync(outsiderId, umbra);
    }

    [Test]
    public async Task Gates_Should_CreateASuiteAndAnswerItWhole_When_ATestLeadCreatesOne()
    {
        var created = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Onboarding"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Name, Is.EqualTo("Onboarding"));
    }

    [Test]
    public async Task Gates_Should_AllowCreateAndRename_When_ATestEngineerOrganisesTheTree()
    {
        var created = await engineerSuites.CreateAsync(banking, SuiteInputs.Named("Engineer's"), null, HttpStatusCode.Created, Cancellation);

        var renamed = await engineerSuites.UpdateAsync(banking, created.Id, SuiteInputs.Named("Renamed"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(renamed.Name, Is.EqualTo("Renamed"));
    }

    [Test]
    public async Task Gates_Should_AllowADeleteSinceV52_When_ATestEngineerDeletesAnEmptySuite()
    {
        await engineerSuites.DeleteAsync(banking, spare, HttpStatusCode.NoContent, Cancellation);

        Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Does.Not.Contain(spare));
    }

    [Test]
    public async Task Gates_Should_RefuseADelete_When_TheCallerIsAReader()
    {
        var response = await readerSuites.DeleteRawAsync(banking, spare, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Does.Contain(spare));
    }

    [Test]
    public async Task Gates_Should_StillReachTheRename_When_TheSameEngineerIsRefusedNothingElse()
    {
        var renamed = await engineerSuites.UpdateAsync(banking, spare, SuiteInputs.Named("Still writable"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(renamed.Id, Is.EqualTo(spare));
    }

    [Test]
    public async Task Gates_Should_AllowADelete_When_TheCallerIsATestLead()
    {
        await leadSuites.DeleteAsync(banking, spare, HttpStatusCode.NoContent, Cancellation);

        Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Does.Not.Contain(spare));
    }

    [Test]
    public async Task Gates_Should_LetAReaderReadAndRefuseEveryWrite_When_TheyHoldProjectReadOnly()
    {
        var read = await readerSuites.ListRawAsync(banking, Cancellation);
        var post = await readerSuites.CreateRawAsync(banking, SuiteInputs.Named("Nope"), null, Cancellation);
        var patch = await readerSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Nope"), null, Cancellation);
        var delete = await readerSuites.DeleteRawAsync(banking, spare, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the read gate every role passes — otherwise the 403s prove nothing");
            Assert.That(post.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(patch.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        });
    }

    [Test]
    public async Task Gates_Should_NamePermissionButNoKey_When_AReaderIsRefused()
    {
        var refused = await readerSuites.CreateRawAsync(banking, SuiteInputs.Named("Nope"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(
            refused.Content,
            Does.Not.Contain("suite:manage").And.Not.Contain("suite:delete").And.Contain("permission"),
            "naming a key publishes the catalogue to a caller who cannot grant it to themselves");
    }

    [Test]
    public async Task Gates_Should_AnswerNotFoundOnEveryVerb_When_AMemberWasGrantedNothing()
    {
        var noGrantSuites = Api.Suites(noGrant);

        var post = await noGrantSuites.CreateRawAsync(banking, SuiteInputs.Named("Nope"), null, Cancellation);
        var patch = await noGrantSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Nope"), null, Cancellation);
        var delete = await noGrantSuites.DeleteRawAsync(banking, spare, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(post.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would confirm the project id names something real");
            Assert.That(patch.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Gates_Should_AnswerUngrantedForeignAndMissingProjectsAlikeWithNoBody_When_ACreateIsSent()
    {
        var ungranted = await leadSuites.CreateRawAsync(locked, SuiteInputs.Named("Nope"), null, Cancellation);
        var foreign = await leadSuites.CreateRawAsync(umbraBanking, SuiteInputs.Named("Nope"), null, Cancellation);
        var absent = await leadSuites.CreateRawAsync(Ids.NewId(), SuiteInputs.Named("Nope"), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "ungranted");
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "foreign");
            Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "absent");
            Assert.That(ungranted.Content, Is.Empty, "a 404 that explains itself is still an oracle");
            Assert.That(foreign.Content, Is.Empty);
            Assert.That(absent.Content, Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_NotRenameASuiteOfAnotherProject_When_TheCallerPassesThisProjectsGate()
    {
        var response = await leadSuites.UpdateRawAsync(banking, lockedSuite, SuiteInputs.Named("Stolen"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await SuiteRows.NameAsync(acme, lockedSuite, Cancellation), Is.EqualTo("Internal"));
    }

    [Test]
    public async Task Gates_Should_NotTouchAnotherCompanysSuite_When_ItsDisplayKeyIsIdentical()
    {
        var patch = await leadSuites.UpdateRawAsync(banking, umbraSuite, SuiteInputs.Named("Stolen"), null, Cancellation);
        var delete = await leadSuites.DeleteRawAsync(banking, umbraSuite, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(patch.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
        Assert.That(await SuiteRows.NameAsync(umbra, umbraSuite, Cancellation), Is.EqualTo("Payments"));
    }

    [Test]
    public async Task Gates_Should_AnswerUnauthorizedOnEveryVerb_When_TheCallerIsAnonymous()
    {
        var anonymous = Api.Suites(string.Empty);

        var post = await anonymous.CreateRawAsync(banking, SuiteInputs.Named("Nope"), null, Cancellation);
        var delete = await anonymous.DeleteRawAsync(banking, spare, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(post.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }
}
