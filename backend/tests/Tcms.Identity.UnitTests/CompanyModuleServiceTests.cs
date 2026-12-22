using System.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tenancy;

namespace Tcms.Identity.UnitTests;

/// <summary>
/// The Billing rule and what a save answers before it reaches the database (plan 050 B2). Storing and auditing are the
/// acceptance tests'.
/// </summary>
[TestFixture]
public sealed class CompanyModuleServiceTests
{
    private const string Rule = "Billing needs Time and Clients switched on.";

    [TestCase(false, false, false, false)]
    [TestCase(false, false, true, false)]
    [TestCase(false, true, false, false)]
    [TestCase(false, true, true, false)]
    [TestCase(true, false, false, false)]
    [TestCase(true, false, true, false)]
    [TestCase(true, false, true, true)]
    [TestCase(true, true, false, false)]
    [TestCase(true, true, true, false)]
    [TestCase(true, true, true, true)]
    public void Should_AcceptTheSwitches_When_BillingHasWhatItNeeds(bool time, bool staffing, bool clients, bool billing) =>
        Assert.That(CompanyModuleService.Errors(new CompanyModulesBody(time, staffing, clients, billing)), Is.Empty);

    [TestCase(false, false, false, true)]
    [TestCase(false, false, true, true)]
    [TestCase(false, true, false, true)]
    [TestCase(false, true, true, true)]
    [TestCase(true, false, false, true)]
    [TestCase(true, true, false, true)]
    public void Should_NameBilling_When_TimeOrClientsIsOff(bool time, bool staffing, bool clients, bool billing)
    {
        var errors = CompanyModuleService.Errors(new CompanyModulesBody(time, staffing, clients, billing));

        Assert.Multiple(() =>
        {
            Assert.That(errors.Keys, Is.EqualTo(new[] { "billing" }));
            Assert.That(errors["billing"], Is.EqualTo(new[] { Rule }));
        });
    }

    [Test]
    public void Should_NameEveryMissingSwitch_When_TheBodyIsEmpty() =>
        Assert.That(
            CompanyModuleService.Errors(new CompanyModulesBody(null, null, null, null)).Keys,
            Is.EquivalentTo(new[] { "time", "staffing", "clients", "billing" }));

    [Test]
    public async Task Should_AnswerNoCompany_When_TheScopeHasNone()
    {
        await using var services = IdentityServices.Build();
        await using var scope = services.CreateAsyncScope();

        var outcome = await scope.ServiceProvider.GetRequiredService<CompanyModuleService>()
            .SaveAsync(Guid.CreateVersion7(), new CompanyModulesBody(true, true, true, true), CancellationToken.None);

        Assert.That(outcome, Is.TypeOf<CompanyModulesSave.NoCompany>());
    }

    [Test]
    public async Task Should_SpanTheRefusedSave_When_TheBodyBreaksTheBillingRule()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.OperationName == "identity.company.set_modules")
                {
                    spans.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        await using var services = IdentityServices.Build();
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Guid.CreateVersion7());

        var outcome = await scope.ServiceProvider.GetRequiredService<CompanyModuleService>()
            .SaveAsync(Guid.CreateVersion7(), new CompanyModulesBody(false, false, false, true), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.TypeOf<CompanyModulesSave.Invalid>());
            Assert.That(spans.Single().GetTagItem("outcome"), Is.EqualTo("invalid"));
        });
    }

    [Test]
    public void Should_RenderEachOutcome_When_TheEndpointAnswers()
    {
        var saved = CompanyModuleEndpoints.Render(
            new CompanyModulesSave.Saved(new ModuleSwitches(Time: true, Staffing: false, Clients: true, Billing: false)));
        var invalid = CompanyModuleEndpoints.Render(
            new CompanyModulesSave.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["billing"] = [Rule] }));
        var noCompany = CompanyModuleEndpoints.Render(new CompanyModulesSave.NoCompany());

        var switches = ((Ok<Http.Contract.CompanyModules>)saved).Value!;
        Assert.Multiple(() =>
        {
            Assert.That((switches.Time, switches.Staffing, switches.Clients, switches.Billing), Is.EqualTo((true, false, true, false)));
            Assert.That(((ProblemResult)invalid).Problem.Status, Is.EqualTo(400));
            Assert.That(((ProblemResult)noCompany).Problem.Status, Is.EqualTo(403));
        });
    }
}
