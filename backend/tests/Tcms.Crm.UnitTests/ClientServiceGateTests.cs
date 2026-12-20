using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Crm.UnitTests;

/// <summary>
/// What <see cref="ClientService"/> decides before it reads a row: the key each operation costs (the Java <c>ClientService</c>'s
/// four), and the refusals a body earns. The connection opens nothing, so a query would fail the test.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ClientServiceGateTests
{
    private static readonly Guid Caller = Guid.Parse("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Company = Guid.Parse("00000000-0000-7000-8000-000000000002");
    private static readonly Guid Target = Guid.Parse("00000000-0000-7000-8000-000000000003");

    private static readonly ClientBody Named = new("Acme Retail", null, null, null, null, null);
    private static readonly ClientContactBody Contact = new("Hanna Lund", null, null, null);

    private static readonly TestCaseData[] Operations =
    [
        Operation("list", "client:read", async provider => await Service(provider).ListAsync(Caller, null, null, CancellationToken.None)),
        Operation("read", "client:read", async provider => await Service(provider).ReadAsync(Caller, Target, CancellationToken.None)),
        Operation("create", "client:create", async provider => await Service(provider).CreateAsync(Caller, Named, CancellationToken.None)),
        Operation("update", "client:edit", async provider => await Service(provider).UpdateAsync(Caller, Target, Named, CancellationToken.None)),
        Operation("delete", "client:delete", async provider => await Service(provider).DeleteAsync(Caller, Target, CancellationToken.None)),
        Operation("add contact", "client:edit", async provider => await Service(provider).AddContactAsync(Caller, Target, Contact, CancellationToken.None)),
        Operation("update contact", "client:edit", async provider => await Service(provider).UpdateContactAsync(Caller, Target, Target, Contact, CancellationToken.None)),
        Operation("remove contact", "client:edit", async provider => await Service(provider).RemoveContactAsync(Caller, Target, Target, CancellationToken.None)),
    ];

    [TestCaseSource(nameof(Operations))]
    public async Task Should_RefuseOnTheOneKey_When_TheCallerDoesNotHoldIt(string permission, Func<IServiceProvider, Task<object>> operation)
    {
        var access = Substitute.For<IProjectAccess>();

        var outcome = await RunAsync(access, Substitute.For<IPeopleDirectory>(), operation);

        Assert.That(outcome.GetType().Name, Is.EqualTo("Forbidden"));
        await access.Received(1).CanDoInCompanyAsync(Caller, permission, Arg.Any<CancellationToken>());
    }

    [TestCase(null)]
    [TestCase("   ")]
    public async Task Should_RefuseTheName_When_ANewClientHasNone(string? name)
    {
        var outcome = await RunAsync(
            Holding(), Substitute.For<IPeopleDirectory>(),
            async provider => await Service(provider).CreateAsync(Caller, Named with { Name = name }, CancellationToken.None));

        Assert.That(outcome, Is.EqualTo(new CrmOutcome<Client>.Invalid("name", "A client needs a name.")));
    }

    [Test]
    public async Task Should_RefuseTheAccountManager_When_TheyAreNoMember()
    {
        var people = Substitute.For<IPeopleDirectory>();
        people.MembersOfAsync(Company, Arg.Any<CancellationToken>()).Returns([new UserRef(null, "Ada", "ada@crm.test", Caller)]);

        var outcome = await RunAsync(
            Holding(), people,
            async provider => await Service(provider).CreateAsync(Caller, Named with { AccountManagerId = Target }, CancellationToken.None));

        Assert.That(
            outcome,
            Is.EqualTo(new CrmOutcome<Client>.Invalid("accountManagerId", "That person is not a member of this company.")));
    }

    [Test]
    public async Task Should_TraceTheCreateWithoutTheName_When_ItIsRefused()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Crm",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);

        await RunAsync(
            Holding(), Substitute.For<IPeopleDirectory>(),
            async provider => await Service(provider).CreateAsync(Caller, Named with { AccountManagerId = Target }, CancellationToken.None));

        var span = spans.Single();
        Assert.Multiple(() =>
        {
            Assert.That(span.OperationName, Is.EqualTo("crm.client.create"));
            Assert.That(span.GetTagItem("outcome"), Is.EqualTo("invalid"));
            Assert.That(span.TagObjects.Select(tag => tag.Value?.ToString()), Has.None.Contains("Acme"));
        });
    }

    private static TestCaseData Operation(string name, string permission, Func<IServiceProvider, Task<object>> operation) =>
        new TestCaseData(permission, operation).SetArgDisplayNames(name);

    private static IProjectAccess Holding()
    {
        var access = Substitute.For<IProjectAccess>();
        access.CanDoInCompanyAsync(Caller, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        return access;
    }

    private static async Task<object> RunAsync(
        IProjectAccess access, IPeopleDirectory people, Func<IServiceProvider, Task<object>> operation)
    {
        await using var provider = CrmServices.Build(access, people);
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Company);
        return await operation(scope.ServiceProvider);
    }

    private static ClientService Service(IServiceProvider provider) => provider.GetRequiredService<ClientService>();
}
