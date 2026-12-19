using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ChannelRow = Tcms.Integration.Persistence.NotificationChannel;
using DeliveryRow = Tcms.Integration.Persistence.NotificationDelivery;
using DeliveryView = Tcms.Http.Contract.NotificationDelivery;
using SubscriptionRow = Tcms.Integration.Persistence.NotificationSubscription;
using SubscriptionView = Tcms.Http.Contract.NotificationSubscription;
using View = Tcms.Http.Contract.NotificationChannel;

namespace Tcms.Integration.Notifications;

/// <summary>
/// A project's notification channels — the Java <c>NotificationChannelService</c>. Reads and writes both take
/// <c>integration:manage</c>. The webhook is sealed on the way in and never comes back out: a view carries its last four
/// characters.
/// </summary>
internal sealed class NotificationChannelService(
    TcmsDbContext db,
    ProjectScope scope,
    SecretCipher cipher,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : INotificationChannelService
{
    public const string Manage = "integration:manage";

    private const int HistoryLimit = 50;

    private const string NameIndex = "uq_notification_channel_name";

    public async Task<GatedRead<IReadOnlyList<View>>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var gate = await scope.CheckAsync(userId, projectId, Manage, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return new(gate);
        }

        var channels = await db.Set<ChannelRow>().AsNoTracking()
            .Where(channel => channel.ProjectId == projectId)
            .OrderBy(channel => channel.Name).ThenBy(channel => channel.Id)
            .ToListAsync(cancellationToken);
        var channelIds = channels.Select(channel => channel.Id).ToList();
        var subscriptions = (await Subscriptions(channelIds).ToListAsync(cancellationToken))
            .ToLookup(subscription => subscription.ChannelId);
        return new(gate, channels.Select(channel => ViewOf(channel, subscriptions[channel.Id])).ToList());
    }

    public async Task<GatedRead<View>> FindAsync(Guid userId, Guid projectId, Guid channelId, CancellationToken cancellationToken)
    {
        var gate = await scope.CheckAsync(userId, projectId, Manage, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return new(gate);
        }

        var channel = await Channel(projectId, channelId).AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        return new(gate, channel is null ? null : await ViewOfAsync(channel, cancellationToken));
    }

    /// <summary>The newest fifty; a null value is a channel that is not this project's.</summary>
    public async Task<GatedRead<IReadOnlyList<DeliveryView>>> HistoryAsync(
        Guid userId, Guid projectId, Guid channelId, CancellationToken cancellationToken)
    {
        var gate = await scope.CheckAsync(userId, projectId, Manage, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed || !await Channel(projectId, channelId).AnyAsync(cancellationToken))
        {
            return new(gate);
        }

        var deliveries = await db.Set<DeliveryRow>().AsNoTracking()
            .Where(delivery => delivery.ChannelId == channelId)
            .OrderByDescending(delivery => delivery.CreatedAt).ThenByDescending(delivery => delivery.Id)
            .Take(HistoryLimit)
            .ToListAsync(cancellationToken);
        return new(gate, deliveries.Select(ViewOf).ToList());
    }

    public async Task<NotificationChannelWrite> CreateAsync(
        Guid userId, Guid projectId, NotificationChannelBody body, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var errors = NotificationChannelEdit.Validate(body, creating: true);
        if (errors.Count > 0)
        {
            return new NotificationChannelWrite.Invalid(errors);
        }

        var name = body.Name!.Trim();
        if (await db.Set<ChannelRow>().AnyAsync(channel => channel.ProjectId == projectId && channel.Name == name, cancellationToken))
        {
            return NameTaken(name);
        }

        var channel = ChannelRow.Create(
            ids.NewId(),
            Company(),
            projectId,
            body.Kind!,
            name,
            body.Enabled == true,
            ChannelConfig.Document(body.Recipients ?? []),
            Seal(body.Secret),
            SecretHint.Of(body.Secret),
            time.GetUtcNow());
        db.Add(channel);
        return await SaveAsync(channel, body, created: true, cancellationToken);
    }

    /// <param name="expectedVersion">The <c>lockVersion</c> the client read, or null for last-write-wins.</param>
    public async Task<NotificationChannelWrite> UpdateAsync(
        Guid userId,
        Guid projectId,
        Guid channelId,
        long? expectedVersion,
        NotificationChannelBody body,
        CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (await Channel(projectId, channelId).FirstOrDefaultAsync(cancellationToken) is not { } channel)
        {
            return new NotificationChannelWrite.NotFound();
        }

        if (expectedVersion is { } expected && expected != channel.LockVersion)
        {
            return new NotificationChannelWrite.Conflict();
        }

        var errors = NotificationChannelEdit.Validate(body, creating: false);
        if (errors.Count > 0)
        {
            return new NotificationChannelWrite.Invalid(errors);
        }

        channel.Apply(body.Name!.Trim(), body.Enabled == true, ChannelConfig.Document(body.Recipients ?? []), time.GetUtcNow());
        if (Seal(body.Secret) is { } sealedSecret)
        {
            channel.ReplaceSecret(sealedSecret, SecretHint.Of(body.Secret));
        }

        return await SaveAsync(channel, body, created: false, cancellationToken);
    }

    /// <summary>The subscriptions and the history go with it, by the schema's cascade.</summary>
    public async Task<NotificationChannelWrite> DeleteAsync(
        Guid userId, Guid projectId, Guid channelId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        return await Channel(projectId, channelId).ExecuteDeleteAsync(cancellationToken) == 0
            ? new NotificationChannelWrite.NotFound()
            : new NotificationChannelWrite.Deleted();
    }

    /// <summary>The channel and its replaced subscriptions in one transaction.</summary>
    private async Task<NotificationChannelWrite> SaveAsync(
        ChannelRow channel, NotificationChannelBody body, bool created, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await Subscriptions([channel.Id]).ExecuteDeleteAsync(cancellationToken);
            var wanted = (body.Subscriptions ?? [])
                .Select(subscription => SubscriptionRow.Of(
                    ids.NewId(), channel.CompanyId, channel.Id, subscription.EventType!, Math.Max(subscription.MinFailures ?? 0, 0)))
                .ToList();
            db.AddRange(wanted);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new NotificationChannelWrite.Saved(await ViewOfAsync(channel, cancellationToken), created);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new NotificationChannelWrite.Conflict();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: NameIndex })
        {
            return NameTaken(channel.Name);
        }
    }

    private static NotificationChannelWrite.Invalid NameTaken(string name) =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["name"] = [$"This project already has a channel called \"{name}\"."],
        });

    private byte[]? Seal(string? secret) => string.IsNullOrWhiteSpace(secret) ? null : cipher.Encrypt(secret.Trim());

    private Guid Company() => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private IQueryable<ChannelRow> Channel(Guid projectId, Guid channelId) =>
        db.Set<ChannelRow>().Where(channel => channel.ProjectId == projectId && channel.Id == channelId);

    private IQueryable<SubscriptionRow> Subscriptions(IReadOnlyList<Guid> channelIds) =>
        db.Set<SubscriptionRow>()
            .Where(subscription => channelIds.Contains(subscription.ChannelId))
            .OrderBy(subscription => subscription.EventType);

    private async Task<View> ViewOfAsync(ChannelRow channel, CancellationToken cancellationToken) =>
        ViewOf(channel, await Subscriptions([channel.Id]).AsNoTracking().ToListAsync(cancellationToken));

    private static View ViewOf(ChannelRow channel, IEnumerable<SubscriptionRow> subscriptions) => new(
        Instant.Of(channel.CreatedAt),
        channel.Enabled,
        channel.Id,
        Enum.Parse<NotificationChannelKind>(channel.Kind),
        channel.LockVersion,
        channel.Name,
        channel.ProjectId,
        ChannelConfig.RecipientsOf(channel.Config),
        channel.SecretHint,
        subscriptions
            .Select(subscription => new SubscriptionView(
                ContractEnum.Parse<NotificationEventType>(subscription.EventType), subscription.Id, subscription.MinFailures))
            .ToList(),
        Instant.Of(channel.UpdatedAt));

    private static DeliveryView ViewOf(DeliveryRow delivery) => new(
        delivery.Attempt,
        delivery.ChannelId,
        Instant.Of(delivery.CreatedAt),
        delivery.Error,
        delivery.EventId,
        delivery.EventType,
        delivery.Id,
        Enum.Parse<NotificationDeliveryStatus>(delivery.Status),
        Instant.Of(delivery.UpdatedAt));

    private async Task<NotificationChannelWrite?> RefusalAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.CheckAsync(userId, projectId, Manage, cancellationToken) switch
        {
            ProjectScope.Gate.Unreachable => new NotificationChannelWrite.NotFound(),
            ProjectScope.Gate.Denied => new NotificationChannelWrite.Forbidden(),
            _ => null,
        };
}
