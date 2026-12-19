using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the ported integration tests meet <c>Tcms.Integration</c>'s own types (plan 029 Q3, plan 025 D32): the tests call these
/// members and never the module's services, and the task named in each body binds it — B3 the tracker halves, B6 the
/// notification ones — without editing a test.
/// </summary>
/// <remarks>
/// <para>
/// A bound member opens one DI scope of <c>host</c>, sets its company to <see cref="ServiceCaller.CompanyId"/> (as
/// <see cref="OutboxFlow"/> does), calls the service as <see cref="ServiceCaller.UserId"/> and maps the answer onto
/// <see cref="Gated{T}"/> or <see cref="Written{T}"/>. It checks nothing itself: the gate, the validation and the company
/// boundary under test are the service's.
/// </para>
/// </remarks>
public static class IntegrationBinding
{
    private const string Tracker = "B3";
    private const string Notifications = "B6";

    // ── Tracker bindings (TrackerBindingService) ──

    public static Task<Gated<IReadOnlyList<TrackerBinding>>> ListBindingsAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, CancellationToken cancellationToken) =>
        Unbound<Gated<IReadOnlyList<TrackerBinding>>>(host, Tracker, cancellationToken);

    /// <summary><c>Allowed</c> with a null value is the service's answer for a binding that is not this project's.</summary>
    public static Task<Gated<TrackerBinding>> FindBindingAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        Unbound<Gated<TrackerBinding>>(host, Tracker, cancellationToken);

    public static Task<Written<TrackerBinding>> CreateBindingAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, TrackerBindingInput input, CancellationToken cancellationToken) =>
        Unbound<Written<TrackerBinding>>(host, Tracker, cancellationToken);

    public static Task<Written<TrackerBinding>> UpdateBindingAsync(
        TcmsAppFactory host,
        ServiceCaller caller,
        Guid projectId,
        Guid bindingId,
        long? expectedVersion,
        TrackerBindingPatch patch,
        CancellationToken cancellationToken) =>
        Unbound<Written<TrackerBinding>>(host, Tracker, cancellationToken);

    public static Task<Written<TrackerBinding>> DeleteBindingAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        Unbound<Written<TrackerBinding>>(host, Tracker, cancellationToken);

    /// <summary>The rows as served: a JSON array, so a test reads the closed key set of what would be sent.</summary>
    public static Task<Gated<ServedList<TrackerConnectedMember>>> ConnectedMembersAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, CancellationToken cancellationToken) =>
        Unbound<Gated<ServedList<TrackerConnectedMember>>>(host, Tracker, cancellationToken);

    // ── Tracker identities (TrackerIdentityService) ──

    public static Task<Written<TrackerIdentity>> ConnectAsync(
        TcmsAppFactory host, ServiceCaller caller, TrackerIdentityInput input, CancellationToken cancellationToken) =>
        Unbound<Written<TrackerIdentity>>(host, Tracker, cancellationToken);

    /// <summary>
    /// <c>ConnectAsync</c> with <paramref name="authMethod"/> as written: the contract's input enum cannot say <c>OAUTH</c>, so the
    /// bound body hands the string to the service as it takes it.
    /// </summary>
    public static Task<Written<TrackerIdentity>> ConnectWithAuthMethodAsync(
        TcmsAppFactory host, ServiceCaller caller, TrackerIdentityInput input, string authMethod, CancellationToken cancellationToken) =>
        Unbound<Written<TrackerIdentity>>(host, Tracker, cancellationToken);

    public static Task<IReadOnlyList<TrackerIdentity>> ListIdentitiesAsync(
        TcmsAppFactory host, ServiceCaller caller, CancellationToken cancellationToken) =>
        Unbound<IReadOnlyList<TrackerIdentity>>(host, Tracker, cancellationToken);

    public static Task<Written<TrackerIdentity>> DisconnectAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid identityId, CancellationToken cancellationToken) =>
        Unbound<Written<TrackerIdentity>>(host, Tracker, cancellationToken);

    public static Task<Written<TrackerConnectionCheck>> TestAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid identityId, CancellationToken cancellationToken) =>
        Unbound<Written<TrackerConnectionCheck>>(host, Tracker, cancellationToken);

    // ── Tracker issues (TrackerIssueService) ──

    public static Task<Gated<TrackerIssueLookup>> LookupAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, string issueId, Guid? bindingId, CancellationToken cancellationToken) =>
        Unbound<Gated<TrackerIssueLookup>>(host, Tracker, cancellationToken);

    public static Task<Gated<TrackerIssueSearch>> SearchAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, string query, Guid? bindingId, CancellationToken cancellationToken) =>
        Unbound<Gated<TrackerIssueSearch>>(host, Tracker, cancellationToken);

    public static Task<Written<TrackerIssueCreated>> FileAsync(
        TcmsAppFactory host,
        ServiceCaller caller,
        Guid projectId,
        TrackerIssueCreateInput input,
        string? idempotencyKey,
        CancellationToken cancellationToken) =>
        Unbound<Written<TrackerIssueCreated>>(host, Tracker, cancellationToken);

    // ── The fake tracker (FakeTrackerAdapter), on a host with Tcms:Integration:Tracker:Fake=true ──

    /// <summary>Forgets every issue, entitlement, broken host and counted call — the Java <c>tracker.reset()</c>.</summary>
    public static void ResetTracker(TcmsAppFactory host) => Unbound(host, Tracker);

    public static void RegisterIssue(TcmsAppFactory host, TrackerIssue issue) => Unbound(host, Tracker);

    public static void Entitle(TcmsAppFactory host, string accountId, string issueId, bool entitled) => Unbound(host, Tracker);

    public static void BreakHost(TcmsAppFactory host, string baseUrl, string message) => Unbound(host, Tracker);

    /// <summary>How many calls have reached the fake.</summary>
    public static int TrackerCalls(TcmsAppFactory host)
    {
        Unbound(host, Tracker);
        return 0;
    }

    // ── Notification channels (NotificationChannelService) ──

    public static Task<Gated<IReadOnlyList<NotificationChannel>>> ListChannelsAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, CancellationToken cancellationToken) =>
        Unbound<Gated<IReadOnlyList<NotificationChannel>>>(host, Notifications, cancellationToken);

    /// <summary><c>Allowed</c> with a null value is the service's answer for a channel that is not this project's.</summary>
    public static Task<Gated<NotificationChannel>> FindChannelAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        Unbound<Gated<NotificationChannel>>(host, Notifications, cancellationToken);

    public static Task<Gated<IReadOnlyList<NotificationDelivery>>> HistoryAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        Unbound<Gated<IReadOnlyList<NotificationDelivery>>>(host, Notifications, cancellationToken);

    public static Task<Written<NotificationChannel>> CreateChannelAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, NotificationChannelInput input, CancellationToken cancellationToken) =>
        Unbound<Written<NotificationChannel>>(host, Notifications, cancellationToken);

    /// <summary>
    /// <c>CreateChannelAsync</c> with one subscription of <paramref name="eventType"/> as written: the contract's input enum cannot
    /// name an event nothing records, so the bound body hands the string to the service as it takes it.
    /// </summary>
    public static Task<Written<NotificationChannel>> CreateChannelWithEventTypeAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, NotificationChannelInput input, string eventType, CancellationToken cancellationToken) =>
        Unbound<Written<NotificationChannel>>(host, Notifications, cancellationToken);

    public static Task<Written<NotificationChannel>> UpdateChannelAsync(
        TcmsAppFactory host,
        ServiceCaller caller,
        Guid projectId,
        Guid channelId,
        long? expectedVersion,
        NotificationChannelInput input,
        CancellationToken cancellationToken) =>
        Unbound<Written<NotificationChannel>>(host, Notifications, cancellationToken);

    public static Task<Written<NotificationChannel>> DeleteChannelAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        Unbound<Written<NotificationChannel>>(host, Notifications, cancellationToken);

    /// <summary>
    /// The notifier handlers of the event types the delivery tests raise, on one fixture's host. Until B6 each is a stand-in that
    /// claims the type and throws, which the dispatcher records on the outbox row. Registered here and not in <c>src/</c>: a pending
    /// handler there would change what 027's and 028's dispatcher tests see for <c>execution.run_completed</c>.
    /// </summary>
    /// <remarks>
    /// <b>B6</b> registers its handlers in <c>AddTcmsIntegration</c> and empties this body — two claimants of one type would run both.
    /// </remarks>
    public static void AddNotifiers(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        string[] eventTypes =
        [
            OutboxEvents.RunCompleted,
            OutboxEvents.ItemAssigned,
            OutboxEvents.ReviewRequested,
            OutboxEvents.ReviewEndorsed,
            OutboxEvents.ReviewChangesRequested,
            OutboxEvents.ReviewApproved,
        ];
        foreach (var eventType in eventTypes)
        {
            services.AddOutboxHandler<JsonElement>(eventType, typeof(PendingNotifier), _ => new PendingNotifier());
        }
    }

    private static Task<T> Unbound<T>(TcmsAppFactory host, string task, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Unbound(host, task);
        return Task.FromResult<T>(default!);
    }

    private static void Unbound(TcmsAppFactory host, string task)
    {
        ArgumentNullException.ThrowIfNull(host);
        throw new NotImplementedException(task);
    }

    private sealed class PendingNotifier : IOutboxHandler<JsonElement>
    {
        public Task HandleAsync(OutboxMessage message, JsonElement payload, CancellationToken cancellationToken) =>
            throw new NotImplementedException(Notifications);
    }
}
