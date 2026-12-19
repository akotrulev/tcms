using Microsoft.AspNetCore.TestHost;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A company, its project and two Test Leads signed in on the notifier host — the Java delivery tests' fixture.</summary>
public sealed record NotificationWorld(Guid Company, Guid Project, Guid Lead, string LeadToken, Guid Peer, string PeerToken);

/// <summary>
/// The host and rows of the end-to-end delivery tests. The channel is written by SQL, its credential sealed under the host's
/// integration key, so that the arrange does not pass through the channel service: the pass under test is the dispatcher's.
/// </summary>
public sealed class NotificationDeliverySeeder(Seed seed, TcmsAppFactory host, IdentityProbe identity)
{
    /// <summary>
    /// A host whose outbox loop is off (the test dispatches), with no wait between attempts, and with the notifier handlers of
    /// <see cref="IntegrationBinding.AddNotifiers"/>.
    /// </summary>
    public static TcmsAppFactory StartHost(string appConnectionString)
    {
        var host = new TcmsAppFactory(appConnectionString, builder =>
        {
            builder.UseSetting("Tcms:Outbox:Enabled", "false");
            builder.UseSetting("Tcms:Outbox:Backoff:0", "00:00:00");
            builder.ConfigureTestServices(IntegrationBinding.AddNotifiers);
        });
        host.Start();
        return host;
    }

    public async Task<NotificationWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var company = await seed.NamedCompanyAsync("Acme", cancellationToken);
        await seed.CompanyDefaultsAsync(company, cancellationToken);
        var project = await seed.NamedProjectAsync(company, "NDOLB", "Online Banking", cancellationToken);
        await seed.ProjectDefaultsAsync(company, project, cancellationToken);
        var lead = await seed.ActiveMemberAsync(company, "notify-lead", "L. Lead", cancellationToken);
        var peer = await seed.ActiveMemberAsync(company, "notify-peer", "P. Peer", cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.TestLead, lead, project, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.TestLead, peer, project, cancellationToken);

        return new NotificationWorld(
            company, project, lead, await SessionAsync(company, lead, cancellationToken), peer, await SessionAsync(company, peer, cancellationToken));
    }

    /// <summary>A Slack channel on <paramref name="webhook"/> with one subscription.</summary>
    public async Task<Guid> ChannelAsync(NotificationWorld world, NotifierChannel channel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(channel);
        var id = await seed.NotificationChannelAsync(
            world.Company,
            world.Project,
            new NotificationChannelRow(
                "SLACK",
                channel.Name,
                channel.Enabled,
                ProviderSecretSealer.Seal(host.IntegrationSecretKey, channel.Webhook),
                $"…{channel.Webhook[^4..]}"),
            cancellationToken);
        await seed.NotificationSubscriptionAsync(world.Company, id, channel.EventType, channel.MinFailures, cancellationToken);
        return id;
    }

    private async Task<string> SessionAsync(Guid company, Guid user, CancellationToken cancellationToken) =>
        host.SessionFor(user, company, await identity.PermissionVersionAsync(user, cancellationToken), Guid.CreateVersion7());
}

/// <summary>A subscribed channel as a delivery test states it.</summary>
public sealed record NotifierChannel(string Name, string Webhook, string EventType, int MinFailures = 0, bool Enabled = true);
