using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Identity.Persistence;

namespace Tcms.Provisioning.UnitTests;

/// <summary>The server-agent account (plan 039) is nobody's: no operator verb makes it an administrator.</summary>
[TestFixture]
public sealed class ServerAgentAccountRefusalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public void Should_RefuseTheReservedAddress_When_ProvisioningACompanyAdmin() =>
        Assert.That(
            () => ProvisionCompanyRequest.Create("acme", "Acme", "Server-Agent@system.invalid", "Agent", null),
            Throws.TypeOf<OperatorUsageException>());

    [Test]
    public async Task Should_FindNoSuchUser_When_GrantingInstanceAdminToTheServerAgent()
    {
        var users = Substitute.For<IAppUserRepository>();
        users.FindByEmailAsync(ServerAgentAccount.Email, Arg.Any<CancellationToken>())
            .Returns(AppUser.Federate(ServerAgentAccount.UserId, ServerAgentAccount.Email, "Server agent", Now));
        var service = new GrantInstanceAdminService(
            null!, users, TimeProvider.System, Substitute.For<IIdGenerator>(), NullLogger<GrantInstanceAdminService>.Instance);

        var result = await service.GrantAsync(ServerAgentAccount.Email, null, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<GrantInstanceAdminResult.NoSuchUser>());
    }
}
