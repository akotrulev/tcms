using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using SourceProject = Tcms.Tracker.Imports.SourceProject;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>POST /imports/source-projects</c>: <c>issue:import</c>, the URL guard, and one <c>502</c>. Ports the Java
/// <c>tracker.imports.ImportSourceProjectsEndpointTest</c> (plan 030 Q3): <see cref="OverTheSource"/> holds what a source answers, over
/// the fake; <see cref="Refusals"/> holds what is refused before any source is reached, and runs on both backends.
/// </summary>
/// <remarks>One case is added: the anonymous <c>401</c> of each of the five import operations.</remarks>
public static class ImportSourceProjectsEndpointTests
{
    private const string Key = "IMPP";

    private const string Name = "Import Projects";

    [TestFixture]
    [Category("DotnetOnly")]
    public sealed class OverTheSource : ImportFixture
    {
        private ImportWorld manager = null!;

        [SetUp]
        public async Task SeedTheManager()
        {
            manager = await SeedImportProjectAsync(Key, Name, "Paula Manager", RoleIds.ProjectManager);
            Source.Holding(new SourceProject("PROJ", "Northwind Storefront", 1482), SourceSnapshots.Of("PROJ", 4));
        }

        [Test]
        public async Task Should_ListWhatTheCredentialSees_When_AProjectManagerAsks()
        {
            var listed = await Api.Imports(manager.Session).SourceProjectsAsync(ImportRequests.Connection(), Cancellation);

            Assert.That(
                listed.Projects.Select(project => (project.Key, project.IssueCount)),
                Is.EqualTo(new[] { ("PROJ", 1482) }));
        }

        [Test]
        public async Task Should_Answer502WithOneTitle_When_TheSourceRefusesTheCredential()
        {
            Source.Rejecting(401);

            var response = await Api.Imports(manager.Session).SourceProjectsRawAsync(ImportRequests.Connection(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadGateway), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Title, Is.EqualTo("The source system did not answer"));
        }
    }

    [TestFixture]
    [Category("BothBackends")]
    public sealed class Refusals : BothBackendsTest
    {
        private string manager = string.Empty;
        private string engineer = string.Empty;

        [SetUp]
        public async Task SeedThePeople()
        {
            var company = await Seed.TrackerCompanyAsync(Cancellation);
            var project = await Seed.TrackerProjectAsync(company, Key, Name, Cancellation);
            var managerId = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
            var engineerId = await Seed.TrackerMemberAsync(company, "Terry Engineer", RoleIds.TestEngineer, [project], Cancellation);
            manager = await IssuedSessionAsync(managerId, company);
            engineer = await IssuedSessionAsync(engineerId, company);
        }

        [Test]
        public async Task Should_Answer403NamingIssueImport_When_ATestEngineerAsks()
        {
            var response = await Api.Imports(engineer).SourceProjectsRawAsync(ImportRequests.Connection(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            var problem = ApiClient.Deserialize<Problem>(response);
            Assert.Multiple(() =>
            {
                Assert.That(problem.Permission, Is.EqualTo("issue:import"));
                Assert.That(problem.Scope, Is.EqualTo(ProblemScope.PROJECT));
            });
        }

        [Test]
        public async Task Should_Answer400_When_TheSiteIsPlainHttp()
        {
            var response = await Api.Imports(manager)
                .SourceProjectsRawAsync(ImportRequests.ConnectionTo("http://northwind.atlassian.net"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("https://"));
        }

        [Test]
        public async Task Should_Answer400NamingTheSwitch_When_TheSiteResolvesIntoThisNetwork()
        {
            var response = await Api.Imports(manager)
                .SourceProjectsRawAsync(ImportRequests.ConnectionTo("https://localhost"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(
                ApiClient.Deserialize<Problem>(response).Detail,
                Does.Contain(ImportRequests.PrivateHostsSetting(Suite.Target)));
        }

        [TestCase(Method.Post, "/api/v1/imports/source-projects")]
        [TestCase(Method.Post, "/api/v1/imports/preview")]
        [TestCase(Method.Get, "/api/v1/imports?projectId=11111111-1111-4111-8111-111111111111")]
        [TestCase(Method.Post, "/api/v1/imports")]
        [TestCase(Method.Get, "/api/v1/imports/11111111-1111-4111-8111-111111111111")]
        public async Task Should_Answer401_When_NoTokenIsSent(Method method, string path)
        {
            var response = await Api.Operations(string.Empty).SendRawAsync(method, path, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
        }
    }
}
