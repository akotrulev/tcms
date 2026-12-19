namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Notification channels, their subscriptions and deliveries written past the API (plan 029 Q3): the delivery tests need a
/// subscribed channel before the module that writes one exists, and the route tests need rows to read and delete on either target.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A channel as <paramref name="row"/> states it; a null secret is a channel with none.</summary>
    public async Task<Guid> NotificationChannelAsync(
        Guid companyId, Guid projectId, NotificationChannelRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO notification_channel (id, company_id, project_id, kind, name, enabled, config, secret, secret_hint, created_at, updated_at)
            VALUES (@id, @company, @project, @kind, @name, @enabled, '{"recipients":[]}'::jsonb, CAST(@secret AS bytea), CAST(@hint AS text), now(), now())
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("kind", row.Kind),
            ("name", row.Name),
            ("enabled", row.Enabled),
            ("secret", (object?)row.Secret ?? DBNull.Value),
            ("hint", (object?)row.SecretHint ?? DBNull.Value));
        return id;
    }

    public async Task<Guid> NotificationSubscriptionAsync(
        Guid companyId, Guid channelId, string eventType, int minFailures, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO notification_subscription (id, company_id, channel_id, event_type, min_failures)
            VALUES (@id, @company, @channel, @event, @failures)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("channel", channelId),
            ("event", eventType),
            ("failures", minFailures));
        return id;
    }

    /// <summary>A delivery row: <c>SENT</c> on its first attempt, of an occurrence no outbox row holds.</summary>
    public async Task<Guid> NotificationDeliveryAsync(Guid companyId, Guid channelId, string eventType, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO notification_delivery (id, company_id, channel_id, event_id, event_type, status, attempt, created_at, updated_at)
            VALUES (@id, @company, @channel, @occurrence, @event, 'SENT', 1, now(), now())
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("channel", channelId),
            ("occurrence", ids.NewId()),
            ("event", eventType));
        return id;
    }

    /// <summary>A manual run under way, keyed <paramref name="row"/>'s way, on the project's default configuration, with no executions.</summary>
    public async Task<Guid> RunInProgressAsync(Guid companyId, Guid projectId, RunRow row, CancellationToken cancellationToken)
    {
        var id = await RunAsync(companyId, projectId, row, cancellationToken);
        await InCompanyAsync(
            companyId, "UPDATE test_run SET status = 'IN_PROGRESS', started_at = now() WHERE id = @run", cancellationToken, ("run", id));
        return id;
    }
}

/// <summary>A <c>notification_channel</c> row: kind, name, whether it is on, and its sealed credential with the hint beside it.</summary>
public sealed record NotificationChannelRow(string Kind, string Name, bool Enabled = true, byte[]? Secret = null, string? SecretHint = null);
