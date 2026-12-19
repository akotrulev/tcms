using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Integration.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ChannelRow = Tcms.Integration.Persistence.NotificationChannel;
using DeliveryRow = Tcms.Integration.Persistence.NotificationDelivery;
using SubscriptionRow = Tcms.Integration.Persistence.NotificationSubscription;

namespace Tcms.Integration.Notifications;

/// <inheritdoc />
internal sealed class NotificationLedger(
    TcmsDbContext db, SecretCipher cipher, ICompanyContext companyContext, TimeProvider time, IIdGenerator ids) : INotificationLedger
{
    public async Task<IReadOnlyList<SubscribedChannel>> SubscribedAsync(
        Guid projectId, string eventType, int? failures, CancellationToken cancellationToken)
    {
        var candidates = await (
                from channel in db.Set<ChannelRow>().AsNoTracking()
                join subscription in db.Set<SubscriptionRow>().AsNoTracking() on channel.Id equals subscription.ChannelId
                where channel.ProjectId == projectId && channel.Enabled && subscription.EventType == eventType
                orderby channel.Name, channel.Id
                select new { channel.Id, channel.Name, channel.Kind, Subscription = subscription })
            .ToListAsync(cancellationToken);
        return candidates
            .Where(candidate => candidate.Subscription.Wants(failures))
            .Select(candidate => new SubscribedChannel(candidate.Id, candidate.Name, candidate.Kind))
            .ToList();
    }

    public async Task<ChannelConfig?> ResolveAsync(Guid channelId, CancellationToken cancellationToken) =>
        await db.Set<ChannelRow>().AsNoTracking().FirstOrDefaultAsync(channel => channel.Id == channelId, cancellationToken)
            is { } channel
            ? ChannelConfig.Of(channel, cipher)
            : null;

    public async Task<bool> BeginAttemptAsync(Guid channelId, Guid eventId, string eventType, CancellationToken cancellationToken)
    {
        var status = await Attempt(channelId, eventId).Select(delivery => delivery.Status).FirstOrDefaultAsync(cancellationToken);
        if (status is not null)
        {
            return status != DeliveryRow.Sent;
        }

        db.Add(DeliveryRow.FirstAttempt(
            ids.NewId(),
            companyContext.CompanyId ?? throw new CompanyContextMissingException(),
            channelId,
            eventId,
            eventType,
            time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task SucceededAsync(Guid channelId, Guid eventId, CancellationToken cancellationToken) =>
        SettleAsync(channelId, eventId, DeliveryRow.Sent, null, cancellationToken);

    public Task FailedAsync(Guid channelId, Guid eventId, string error, CancellationToken cancellationToken) =>
        SettleAsync(channelId, eventId, DeliveryRow.Failed, DeliveryRow.Truncate(error), cancellationToken);

    /// <summary>One statement: nothing is tracked, and a channel deleted meanwhile updates no row.</summary>
    private Task SettleAsync(Guid channelId, Guid eventId, string status, string? error, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return Attempt(channelId, eventId).ExecuteUpdateAsync(
            row => row
                .SetProperty(delivery => delivery.Status, status)
                .SetProperty(delivery => delivery.Attempt, delivery => delivery.Attempt + 1)
                .SetProperty(delivery => delivery.Error, error)
                .SetProperty(delivery => delivery.UpdatedAt, now),
            cancellationToken);
    }

    private IQueryable<DeliveryRow> Attempt(Guid channelId, Guid eventId) =>
        db.Set<DeliveryRow>().Where(delivery => delivery.ChannelId == channelId && delivery.EventId == eventId);
}
