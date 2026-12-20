using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Integration.Notifications;
using Tcms.Tenancy;

namespace Tcms.Server.Seeding;

/// <summary>Two notification channels of two kinds, and the two non-human principals' API tokens.</summary>
public sealed partial class DemoIntegrationSeeder(
    INotificationChannelService channels,
    IApiTokenService tokens,
    TimeProvider time,
    ILogger<DemoIntegrationSeeder> logger)
{
    public async Task ChannelsAsync(
        DemoCast cast, Guid projectId, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        var created = 0;
        created += await ChannelAsync(
            cast,
            projectId,
            new NotificationChannelBody(
                "SLACK",
                "#quality-alerts",
                true,
                [],
                "https://hooks.slack.test/services/T000/B000/seeded-demo-webhook",
                [new(OutboxEvents.RunCompleted, 1), new(OutboxEvents.ReviewRequested, 0)]),
            report,
            cancellationToken);
        created += await ChannelAsync(
            cast,
            projectId,
            new NotificationChannelBody(
                "EMAIL",
                "Release leads",
                true,
                ["lead@northwind.test", "admin@northwind.test"],
                null,
                [new(OutboxEvents.ReviewApproved, 0)]),
            report,
            cancellationToken);

        if (created > 0)
        {
            report.Line(label, $"{created} notification channel{(created == 1 ? "" : "s")} and their subscriptions");
        }
    }

    /// <summary>Only the agent's token expires: it is refused without one, living on somebody's machine.</summary>
    public async Task TokensAsync(
        DemoCast cast, Guid projectId, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        await TokenAsync(cast, projectId, Role.AutomationServiceId, "Nightly CI", null, report, cancellationToken);
        await TokenAsync(
            cast, projectId, Role.AgentId, "Case-drafting agent", time.GetUtcNow().AddDays(90), report, cancellationToken);
        report.Line(label, "two API tokens (Automation Service, Agent)");
    }

    /// <returns>One when the channel landed. A name already taken is a re-run's expected refusal and says nothing.</returns>
    private async Task<int> ChannelAsync(
        DemoCast cast, Guid projectId, NotificationChannelBody body, DemoSeedReport report, CancellationToken cancellationToken)
    {
        var outcome = await channels.CreateAsync(cast.AdminId, projectId, body, cancellationToken);
        if (outcome is NotificationChannelWrite.Saved)
        {
            return 1;
        }

        if (outcome is not NotificationChannelWrite.Invalid)
        {
            Refuse(report, DemoElement.Channel, $"Channel '{body.Name}' was refused: {outcome.GetType().Name}");
        }

        return 0;
    }

    private async Task TokenAsync(
        DemoCast cast,
        Guid projectId,
        Guid roleId,
        string tokenName,
        DateTimeOffset? expiresAt,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        var outcome = await tokens.IssueAsync(
            cast.AdminId, new ApiTokenRequest(tokenName, roleId, projectId, expiresAt), cancellationToken);
        if (outcome is not ApiTokenOutcome.Issued)
        {
            var why = outcome is ApiTokenOutcome.Invalid invalid
                ? $"Invalid {DemoRefusals.Fields(invalid.Errors)}"
                : outcome.GetType().Name;
            Refuse(report, DemoElement.Token, $"Token '{tokenName}' was refused: {why}");
        }
    }

    private void Refuse(DemoSeedReport report, string element, string refusal)
    {
        LogRefused(refusal);
        report.Refusal(element, refusal);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo seed: {Refusal}")]
    private partial void LogRefused(string refusal);
}
