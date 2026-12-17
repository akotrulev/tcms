using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// <c>/projects/{projectId}/repositories</c>, reference data with two gates: the list is <c>project:read</c> (a Test
/// Engineer reads it), the writes are <c>project:settings</c>. <c>primary</c> is computed — the first by position — so
/// deleting it promotes the next; a PATCH replaces all five values; a duplicate name and a blank build command are field
/// errors, not constraint violations; an unreachable project or a repository of another project is <c>404</c>. Ported
/// from <c>backend/src/test/java/com/tcms/project/ProjectRepoTest.java</c>.
/// </summary>
/// <remarks>
/// The Java class stood on <c>TrackerEndpointTestBase</c> over a real database; this is HTTP over seeded rows on either
/// backend. Each test has its own Acme with Atlas (its project defaults run), a Test Lead and a Test Engineer on it.
/// One anonymous-<c>401</c> case is added beyond the Java's.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ProjectRepoTests : BothBackendsTest
{
    private Guid atlas;
    private string lead = string.Empty;
    private string dev = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        var acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        atlas = await Seed.NamedProjectAsync(acme, "REPA", "Atlas", Cancellation);
        await Seed.ProjectDefaultsAsync(acme, atlas, Cancellation);

        var leadId = await Seed.ActiveMemberAsync(acme, "repos-lead", "L. Lead", Cancellation);
        var devId = await Seed.ActiveMemberAsync(acme, "repos-dev", "D. Developer", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, atlas, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, devId, atlas, Cancellation);

        lead = await IssuedSessionAsync(leadId, acme);
        dev = await IssuedSessionAsync(devId, acme);
    }

    [Test]
    public async Task Should_ListNothing_When_TheProjectSpansNoRepository()
    {
        var listed = await Api.ProjectRepositories(dev).ListAsync(atlas, Cancellation);

        Assert.That(listed, Is.Empty, "normal, not degraded");
    }

    [Test]
    public async Task Should_AppendInOrderAndMakeTheFirstPrimary_When_TwoAreAdded()
    {
        await Api.ProjectRepositories(lead).AddAsync(atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "npm ci && npm test"), HttpStatusCode.Created, Cancellation);
        await Api.ProjectRepositories(lead).AddAsync(atlas, ProjectRepositoryInputs.Northwind("acme-api", "./gradlew build"), HttpStatusCode.Created, Cancellation);

        var listed = await Api.ProjectRepositories(dev).ListAsync(atlas, Cancellation);

        Assert.That(
            listed.Select(repository => (repository.Name, repository.Position, repository.Primary)),
            Is.EqualTo(new[] { ("acme-storefront", 0, true), ("acme-api", 1, false) }));
    }

    [Test]
    public async Task Should_PromoteTheNext_When_ThePrimaryIsDeleted()
    {
        var first = await Api.ProjectRepositories(lead).AddAsync(
            atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "npm ci && npm test"), HttpStatusCode.Created, Cancellation);
        await Api.ProjectRepositories(lead).AddAsync(atlas, ProjectRepositoryInputs.Northwind("acme-api", "./gradlew build"), HttpStatusCode.Created, Cancellation);

        var deleted = await Api.ProjectRepositories(lead).DeleteRawAsync(atlas, first.Id, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        var listed = await Api.ProjectRepositories(dev).ListAsync(atlas, Cancellation);
        Assert.That(
            listed.Select(repository => (repository.Name, repository.Primary)),
            Is.EqualTo(new[] { ("acme-api", true) }),
            "primary is computed, not stored");
    }

    [Test]
    public async Task Should_ReplaceTheValues_When_ARepositoryIsPatched()
    {
        var added = await Api.ProjectRepositories(lead).AddAsync(
            atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "npm ci && npm test"), HttpStatusCode.Created, Cancellation);

        var edited = await Api.ProjectRepositories(lead).EditAsync(
            atlas, added.Id, ProjectRepositoryInputs.Northwind("acme-web", "npm run verify"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.Name, Is.EqualTo("acme-web"));
            Assert.That(edited.BuildCommand, Is.EqualTo("npm run verify"));
            Assert.That(edited.Primary, Is.True);
        });
    }

    [Test]
    public async Task Should_FileAFieldErrorOnName_When_TheNameIsTaken()
    {
        await Api.ProjectRepositories(lead).AddAsync(atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "npm ci && npm test"), HttpStatusCode.Created, Cancellation);

        var response = await Api.ProjectRepositories(lead).AddRawAsync(atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "npm test"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"a field error, not a constraint: {response.Content}");
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("name"), response.Content);
    }

    [Test]
    public async Task Should_FileAFieldErrorOnBuildCommand_When_TheCommandIsBlank()
    {
        var response = await Api.ProjectRepositories(lead).AddRawAsync(atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "  "), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("buildCommand"), "one command per repository, always");
    }

    [Test]
    public async Task Should_ServeTheListAndRefuseTheWrite_When_ATestEngineerAsks()
    {
        await Api.ProjectRepositories(lead).AddAsync(atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "npm ci && npm test"), HttpStatusCode.Created, Cancellation);

        var read = await Api.ProjectRepositories(dev).ListRawAsync(atlas, Cancellation);
        var write = await Api.ProjectRepositories(dev).AddRawAsync(atlas, ProjectRepositoryInputs.Northwind("acme-api", "./gradlew build"), Cancellation);

        Assert.That(
            new[] { read.StatusCode, write.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.OK, HttpStatusCode.Forbidden }),
            "the two gates are different keys");
        Assert.That(ApiClient.Deserialize<Problem>(write).Permission, Is.EqualTo("project:settings"));
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheProjectIsUnreachable()
    {
        var response = await Api.ProjectRepositories(lead).ListRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheRepositoryIsNotThisProjects()
    {
        var response = await Api.ProjectRepositories(lead).DeleteRawAsync(atlas, Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 404, not an edit");
    }

    [Test]
    public async Task Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.ProjectRepositories(string.Empty).ListRawAsync(atlas, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
