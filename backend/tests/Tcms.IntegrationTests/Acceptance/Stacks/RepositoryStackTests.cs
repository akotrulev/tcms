using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC22 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: a Manager sets the stack a repository ships in (TP-070,
/// TP-071). On a <c>PATCH</c> an absent <c>stackId</c> leaves the stack and <c>null</c> clears it. A stack that is archived or belongs to
/// another project is <c>400</c> on the field <c>stackId</c> (the contract's text), which supersedes the test plan's assumption of
/// <c>422 stack-archived</c> and <c>404</c> (OQ15). Red until B2: the old operation takes no <c>stackId</c>.
/// </summary>
[TestFixture]
public sealed class RepositoryStackTests : StacksTest
{
    [Test, Category("AC22"), Category("TP-070")]
    public async Task Should_ShowTheStackOnTheRepository_When_AManagerSetsIt()
    {
        var backend = await Flow.StackAsync("Backend");
        var repository = await Flow.RepositoryAsync("payments-service");
        var repositories = Api.ProjectRepositories(World.Manager.Token);

        var response = await repositories.EditJsonRawAsync(
            World.Project, repository, RepositoryBodies.Replacement("payments-service").With("stackId", backend.Stack), Cancellation);

        var listed = await repositories.ListAsync(World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<ProjectRepository>(response).StackId, Is.EqualTo(backend.Stack));
            Assert.That(listed.Single(row => row.Id == repository).StackId, Is.EqualTo(backend.Stack));
        });
    }

    [Test, Category("AC22"), Category("TP-070")]
    public async Task Should_SetTheStack_When_AManagerAddsARepositoryNamingOne()
    {
        var backend = await Flow.StackAsync("Backend");

        var response = await Api.ProjectRepositories(World.Manager.Token).AddJsonRawAsync(
            World.Project, RepositoryBodies.Replacement("payments-service").With("stackId", backend.Stack), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(ApiClient.Deserialize<ProjectRepository>(response).StackId, Is.EqualTo(backend.Stack));
        });
    }

    [Test, Category("AC22"), Category("TP-070")]
    public async Task Should_LeaveTheStack_When_StackIdIsAbsentFromTheEdit()
    {
        var backend = await Flow.StackAsync("Backend");
        var repository = await Flow.RepositoryAsync("payments-service", backend.Stack);

        var response = await Api.ProjectRepositories(World.Manager.Token).EditJsonRawAsync(
            World.Project, repository, RepositoryBodies.Replacement("payments-service").With("buildCommand", "make all"), Cancellation);

        var stored = await StackRows.RepositoryStackAsync(World.Company, repository, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<ProjectRepository>(response).BuildCommand, Is.EqualTo("make all"));
            Assert.That(stored, Is.EqualTo(backend.Stack), "absent leaves the stack");
        });
    }

    [Test, Category("AC22"), Category("TP-070")]
    public async Task Should_ClearTheStack_When_StackIdIsNullInTheEdit()
    {
        var backend = await Flow.StackAsync("Backend");
        var repository = await Flow.RepositoryAsync("payments-service", backend.Stack);

        var response = await Api.ProjectRepositories(World.Manager.Token).EditJsonRawAsync(
            World.Project, repository, RepositoryBodies.Replacement("payments-service").With("stackId", null), Cancellation);

        var stored = await StackRows.RepositoryStackAsync(World.Company, repository, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(stored, Is.Null, "null clears the stack");
        });
    }

    [TestCase("Member")]
    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC22"), Category("TP-071")]
    public async Task Should_Answer403AndChangeNothing_When_TheCallerIsNotAManager(string actor)
    {
        var backend = await Flow.StackAsync("Backend");
        var repository = await Flow.RepositoryAsync("payments-service");

        var response = await Api.ProjectRepositories(Actor(actor).Token).EditJsonRawAsync(
            World.Project, repository, RepositoryBodies.Replacement("payments-service").With("stackId", backend.Stack), Cancellation);

        var stored = await StackRows.RepositoryStackAsync(World.Company, repository, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(stored, Is.Null);
        });
    }

    [Test, Category("AC22"), Category("AC14"), Category("TP-071")]
    public async Task Should_Answer400OnStackId_When_TheStackIsArchived()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var repository = await Flow.RepositoryAsync("payments-service");

        var response = await Api.ProjectRepositories(World.Manager.Token).EditJsonRawAsync(
            World.Project, repository, RepositoryBodies.Replacement("payments-service").With("stackId", legacy), Cancellation);

        var stored = await StackRows.RepositoryStackAsync(World.Company, repository, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("stackId"));
            Assert.That(stored, Is.Null);
        });
    }

    [Test, Category("AC22"), Category("AC24"), Category("TP-071")]
    public async Task Should_Answer400OnStackId_When_TheStackBelongsToAnotherProject()
    {
        var repository = await Flow.RepositoryAsync("payments-service");

        var response = await Api.ProjectRepositories(World.Manager.Token).EditJsonRawAsync(
            World.Project, repository, RepositoryBodies.Replacement("payments-service").With("stackId", World.OtherMain), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("stackId"));
        });
    }
}
