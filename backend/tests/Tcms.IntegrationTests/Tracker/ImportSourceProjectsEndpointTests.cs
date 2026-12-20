using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using SourceProject = Tcms.Tracker.Imports.SourceProject;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>POST /imports/source-projects</c>: <c>project:contribute</c>, the URL guard, and one <c>502</c>. Ports the Java
/// <c>tracker.imports.ImportSourceProjectsEndpointTest</c> (plan 030 Q3): <see cref="OverTheSource"/> holds what a source answers, over
/// the fake; <see cref="Refusals"/> holds what is refused before any source is reached, and runs on both backends.
/// </summary>
/// <remarks>One case is added: the anonymous <c>401</c> of each of the five import operations.</remarks>
public static class ImportSourceProjectsEndpointTests
{
    private const string Key = "IMPP";

    private const string Name = "Import Projects";

    [TestFixture]
    public sealed class OverTheSource : ImportFixture
    {
        private ImportWorld manager = null!;

        [SetUp]
        public async Task SeedTheManager()
        {
            manager = await SeedImportProjectAsync(Key, Name, "Paula Manager", RoleIds.Manager);
            Source.Holding(new SourceProject("PROJ", "Northwind Storefront", 1482), SourceSnapshots.Of("PROJ", 4));
        }

        [Test]
        public async Task Should_ListWhatTheCredentialSees_When_AManagerAsks()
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
    public sealed class Refusals : ApiTest
    {
        private string manager = string.Empty;
        private string reader = string.Empty;

        [SetUp]
        public async Task SeedThePeople()
        {
            var company = await Seed.TrackerCompanyAsync(Cancellation);
            var project = await Seed.TrackerProjectAsync(company, Key, Name, Cancellation);
            var managerId = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
            var readerId = await Seed.TrackerMemberAsync(company, "Rita Reader", RoleIds.AutomationService, [project], Cancellation);
            manager = await IssuedSessionAsync(managerId, company);
            reader = await IssuedSessionAsync(readerId, company);
        }

        [Test]
        public async Task Should_Answer403NamingContribute_When_AReaderAsks()
        {
            var response = await Api.Imports(reader).SourceProjectsRawAsync(ImportRequests.Connection(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            var problem = ApiClient.Deserialize<Problem>(response);
            Assert.Multiple(() =>
            {
                Assert.That(problem.Permission, Is.EqualTo("project:contribute"));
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
