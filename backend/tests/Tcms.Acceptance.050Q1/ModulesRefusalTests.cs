using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>AC6: every operation of a switched-off module refuses every caller and writes nothing.</summary>
[TestFixture]
public sealed class ModulesRefusalTests : ModulesTest
{
    [Test]
    [Category("AC6")]
    [Category("TP-019")]
    public async Task Should_RefuseAndWriteNothing_When_TheModuleIsOff(
        [ValueSource(typeof(ModulesOperations), nameof(ModulesOperations.All))] ModulesOperation operation,
        [Values] ModulesCaller caller)
    {
        var company = await Seed.BareCompanyAsync($"mod-off-{Ids.NewId():N}", Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var records = await Seeder.RecordsAsync(company, admin, Cancellation);
        var bearer = await Seeder.BearerAsync(caller, records, Cancellation);
        var before = await Snapshot.TakeAsync(company, Cancellation, "api_token");

        var response = await Modules(bearer).SendRawAsync(
            operation.Method,
            records.Fill(operation.Target ?? operation.Path),
            operation.Json is { } json ? records.Fill(json) : null,
            Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{operation} as {caller}: {response.Content}");
        var problem = ApiClient.Deserialize<Problem>(response);
        var after = await Snapshot.TakeAsync(company, Cancellation, "api_token");
        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo(ModulesExpected.Type), "type");
            Assert.That(problem.Title, Is.EqualTo(ModulesExpected.Title), "title");
            Assert.That(problem.Detail, Is.EqualTo(operation.Sentence), "detail");
            Assert.That(problem.Permission, Is.Null, "permission");
            Assert.That(problem.Scope, Is.Null, "scope");
            Assert.That(after, Is.EqualTo(before), "rows of the company");
        });
    }
}
