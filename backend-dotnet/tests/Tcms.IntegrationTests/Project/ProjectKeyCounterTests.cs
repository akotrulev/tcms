using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// <c>project_key_sequence</c> — one row per project, written by <c>tcms_seed_project_defaults</c> on every path that
/// makes a project — through the endpoint path: <c>POST /projects</c> leaves the project's counter at 1, and the
/// function still seeds every one of its seven blocks. Ported from
/// <c>backend/src/test/java/com/tcms/tenancy/ProjectKeySequenceSchemaTest.java</c> (re-filed to the project module,
/// plan 025 D36).
/// </summary>
/// <remarks>
/// <para>The Java class had four tests. <c>projectCreationSeedsTheCounter</c> is here, over HTTP as a Company Admin
/// where the Java called <c>ProjectCreateService</c> after activating a provisioned administrator.
/// <c>theSeedFunctionStillSeedsEveryBlock</c> is here too, its project made through <c>POST /projects</c> where the Java
/// provisioned one: the subject is the function, which both paths call. <c>noSeededProjectIsWithoutOneAndNoCounterIsOrphaned</c>
/// reads every company as the superuser and is <see cref="ProjectKeyCounterSweepTests"/> (DotnetOnly).
/// <c>provisioningSeedsTheCounter</c>'s subject is the <c>provision-company</c> verb, and it is Q7's (plan 026 D19).</para>
/// <para>The class avoids the word the 025 gate filters on (<c>Schema</c>), so it does not join that filter.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ProjectKeyCounterTests : BothBackendsTest
{
    private Guid company;
    private string admin = string.Empty;

    [SetUp]
    public async Task SeedTheCompany()
    {
        company = await Seed.NamedCompanyAsync("Pks Second Ltd", Cancellation);
        await Seed.CompanyDefaultsAsync(company, Cancellation);
        var adminId = await Seed.ActiveMemberAsync(company, "pks-admin", "Ops Person", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, adminId, Cancellation);
        admin = await IssuedSessionAsync(adminId, company);
    }

    [Test]
    public async Task Should_SeedTheCounterAtOne_When_AProjectIsCreatedThroughTheEndpoint()
    {
        var created = await Api.Projects(admin).CreateAsync(
            new ProjectInput(null, null, null, "PKS2", "Pks Second Product"), HttpStatusCode.Created, Cancellation);

        var next = await ProjectRows.KeyCounterNextValueAsync(company, created.Id, Cancellation);

        Assert.That(next, Is.EqualTo(1L), "a project with no counter cannot number its first issue, and fails as an empty result");
    }

    [Test]
    public async Task Should_SeedAllSevenBlocks_When_TheSeedFunctionRunsForANewProject()
    {
        var created = await Api.Projects(admin).CreateAsync(
            new ProjectInput(null, null, null, "PKSB", "Pks Blocks Product"), HttpStatusCode.Created, Cancellation);

        var dimensions = await ProjectRows.RowsInProjectAsync(company, "classification_dimension", created.Id, Cancellation);
        var statuses = await ProjectRows.RowsInProjectAsync(company, "case_status", created.Id, Cancellation);
        var configurations = await ProjectRows.RowsInProjectAsync(company, "configuration", created.Id, Cancellation);
        var docSpaces = await ProjectRows.RowsInProjectAsync(company, "doc_space", created.Id, Cancellation);
        var counters = await ProjectRows.RowsInProjectAsync(company, "project_key_sequence", created.Id, Cancellation);
        var issueStatuses = await ProjectRows.RowsInProjectAsync(company, "issue_status", created.Id, Cancellation);
        var issueTypes = await ProjectRows.RowsInProjectAsync(company, "issue_type", created.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(dimensions, Is.EqualTo(1L), "classification_dimension");
            Assert.That(statuses, Is.EqualTo(7L), "case_status");
            Assert.That(configurations, Is.EqualTo(1L), "configuration");
            Assert.That(docSpaces, Is.EqualTo(1L), "doc_space");
            Assert.That(counters, Is.EqualTo(1L), "project_key_sequence");
            Assert.That(issueStatuses, Is.EqualTo(11L), "issue_status");
            Assert.That(issueTypes, Is.EqualTo(6L), "issue_type");
        });
    }
}
