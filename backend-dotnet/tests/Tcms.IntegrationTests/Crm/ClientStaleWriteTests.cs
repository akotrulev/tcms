using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Crm;
using Tcms.Crm.Persistence;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Crm;

/// <summary>
/// A lost <c>lock_version</c> race is a 409 (plan 032 §5), not an unhandled failure. No threads: the scope reads the row, another
/// connection bumps it, and the service then writes over what it read.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ClientStaleWriteTests : DotnetOnlyTest
{
    private Guid company;
    private Guid client;
    private Guid admin;

    [SetUp]
    public async Task SeedTheClientAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        admin = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
    }

    [Test]
    public async Task Should_AnswerStale_When_AnotherWriterTookTheVersionFirst()
    {
        var outcome = await new HostUnitOfWork(App).RunAsync(
            company,
            async provider =>
            {
                await provider.GetRequiredService<TcmsDbContext>().Set<Client>()
                    .SingleAsync(row => row.Id == client, Cancellation);
                await BumpTheVersionAsync();
                return await provider.GetRequiredService<ClientService>().UpdateAsync(
                    admin, client, new ClientBody("Acme Group", null, null, null, null, null), Cancellation);
            },
            Cancellation);

        Assert.That(outcome, Is.EqualTo(new CrmOutcome<Tcms.Http.Contract.Client>.Stale("client")));
    }

    private async Task BumpTheVersionAsync()
    {
        await using var other = await SqlSession.SuperuserAsync(Connections, Cancellation);
        await other.ExecuteAsync(
            "UPDATE client SET lock_version = lock_version + 1 WHERE id = @id", Cancellation, ("id", client));
    }
}
