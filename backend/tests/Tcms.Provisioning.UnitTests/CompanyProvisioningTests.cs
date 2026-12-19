using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Provisioning.UnitTests;

/// <summary>
/// What a provisioning run leaves in the audit trail, and what it must not leave in its caller. The rows it writes are the
/// integration suite's (<c>ProvisionCompanyVerbTests</c>).
/// </summary>
[TestFixture]
public sealed class CompanyProvisioningTests
{
    private static readonly ProvisionCompanyRequest Request =
        ProvisionCompanyRequest.Create("acme", "Acme", "ops@acme.test", "Ops", null);

    private static readonly ProvisionCompanyResult Result = new(
        new Guid("7d000000-0000-4000-8000-000000000001"),
        true,
        new Guid("7d000000-0000-4000-8000-000000000002"),
        false,
        true,
        true,
        1,
        null,
        false,
        "http://localhost:5173/accept-invitation?token=a-live-secret",
        null);

    [Test]
    public void Should_RecordThatALinkWasMintedAndNeverTheLink_When_TheRunIsAudited()
    {
        var changes = CompanyProvisioningService.ChangesOf(Request, Result);

        Assert.Multiple(() =>
        {
            Assert.That(changes["invitationIssued"]?.GetValue<bool>(), Is.True);
            Assert.That(changes.ToJsonString(), Does.Not.Contain("a-live-secret"), "any reader of the trail could become the administrator");
            Assert.That(changes["adminEmail"]?.GetValue<string>(), Is.EqualTo("ops@acme.test"));
            Assert.That(changes.ContainsKey("projectId"), Is.False);
        });
    }

    [Test]
    public void Should_RecordTheProject_When_OneWasAsked()
    {
        var projectId = new Guid("7d000000-0000-4000-8000-000000000003");

        var changes = CompanyProvisioningService.ChangesOf(Request, Result with { ProjectId = projectId });

        Assert.That(changes["projectId"]?.GetValue<string>(), Is.EqualTo(projectId.ToString()));
    }

    /// <summary>The Java <c>doesNotLeakCompanyContext</c>'s intent (plan 026 D21): the command's scopes are its own.</summary>
    [Test]
    public async Task Should_LeaveTheCallersScopeWithNoCompany_When_ACommandRuns()
    {
        await using var provider = ProvisioningServices.Build(ProvisioningServices.Refused);
        await using var caller = provider.CreateAsyncScope();
        var command = caller.ServiceProvider.GetServices<IOperatorCommand>()
            .Single(candidate => candidate.Name == OperatorCommands.ProvisionCompany);

        var failure = Assert.CatchAsync(() => command.RunAsync(
            new OperatorOptions(["--slug=acme", "--name=Acme", "--admin-email=ops@acme.test", "--admin-name=Ops"]), CancellationToken.None));

        Assert.That(failure?.GetBaseException(), Is.InstanceOf<SocketException>(), "precondition: the command got as far as its scope");
        var context = caller.ServiceProvider.GetRequiredService<ICompanyContext>();
        Assert.That((context.CompanyId, context.IsInstance), Is.EqualTo(((Guid?)null, false)));
    }

    [Test]
    public async Task Should_RefuseToProvision_When_TheScopeHasNoCompany()
    {
        await using var provider = ProvisioningServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<CompanyProvisioningService>();

        Assert.ThrowsAsync<CompanyContextMissingException>(() => service.ProvisionAsync(Request, CancellationToken.None));
    }
}
