using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Integration;
using Tcms.Integration.Notifications;
using Tcms.Integration.Tracker;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the ported integration tests meet <c>Tcms.Integration</c>'s own types (plan 029 Q3, plan 025 D32): the tests call these
/// members and never the module's services. B3 bound the tracker halves and B6 the notification ones, without editing a test.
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
    // ── Tracker bindings (TrackerBindingService) ──

    public static Task<Gated<IReadOnlyList<TrackerBinding>>> ListBindingsAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerBindingService bindings) =>
            Read(await bindings.ListAsync(caller.UserId, projectId, cancellationToken)));

    /// <summary><c>Allowed</c> with a null value is the service's answer for a binding that is not this project's.</summary>
    public static Task<Gated<TrackerBinding>> FindBindingAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerBindingService bindings) =>
            Read(await bindings.FindAsync(caller.UserId, projectId, bindingId, cancellationToken)));

    public static Task<Written<TrackerBinding>> CreateBindingAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, TrackerBindingInput input, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerBindingService bindings) =>
            Answer(await bindings.CreateAsync(caller.UserId, projectId, AsSent<TrackerBindingBody>(input), cancellationToken)));

    public static Task<Written<TrackerBinding>> UpdateBindingAsync(
        TcmsAppFactory host,
        ServiceCaller caller,
        Guid projectId,
        Guid bindingId,
        long? expectedVersion,
        TrackerBindingPatch patch,
        CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerBindingService bindings) =>
            Answer(await bindings.UpdateAsync(
                caller.UserId, projectId, bindingId, expectedVersion, AsSent<TrackerBindingPatchBody>(patch), cancellationToken)));

    public static Task<Written<TrackerBinding>> DeleteBindingAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerBindingService bindings) =>
            Answer(await bindings.DeleteAsync(caller.UserId, projectId, bindingId, cancellationToken)));

    /// <summary>The rows as served: a JSON array, so a test reads the closed key set of what would be sent.</summary>
    public static Task<Gated<ServedList<TrackerConnectedMember>>> ConnectedMembersAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerBindingService bindings) =>
        {
            var read = await bindings.ConnectedMembersAsync(caller.UserId, projectId, cancellationToken);
            return new Gated<ServedList<TrackerConnectedMember>>(
                Reach(read.Gate), read.Value is null ? null : new(Serve(read.Value)));
        });

    // ── Tracker identities (TrackerIdentityService) ──

    public static Task<Written<TrackerIdentity>> ConnectAsync(
        TcmsAppFactory host, ServiceCaller caller, TrackerIdentityInput input, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerIdentityService identities) =>
            Answer<TrackerIdentity>(await identities.ConnectAsync(
                caller.UserId, AsSent<TrackerIdentityBody>(input), cancellationToken)));

    /// <summary>
    /// <c>ConnectAsync</c> with <paramref name="authMethod"/> as written: the contract's input enum cannot say <c>OAUTH</c>, so the
    /// bound body hands the string to the service as it takes it.
    /// </summary>
    public static Task<Written<TrackerIdentity>> ConnectWithAuthMethodAsync(
        TcmsAppFactory host, ServiceCaller caller, TrackerIdentityInput input, string authMethod, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerIdentityService identities) =>
            Answer<TrackerIdentity>(await identities.ConnectAsync(
                caller.UserId, AsSent<TrackerIdentityBody>(input) with { AuthMethod = authMethod }, cancellationToken)));

    public static Task<IReadOnlyList<TrackerIdentity>> ListIdentitiesAsync(
        TcmsAppFactory host, ServiceCaller caller, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, (TrackerIdentityService identities) => identities.ListAsync(caller.UserId, cancellationToken));

    public static Task<Written<TrackerIdentity>> DisconnectAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid identityId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerIdentityService identities) =>
            Answer<TrackerIdentity>(await identities.DisconnectAsync(caller.UserId, identityId, cancellationToken)));

    public static Task<Written<TrackerConnectionCheck>> TestAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid identityId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerIdentityService identities) =>
            Answer<TrackerConnectionCheck>(await identities.TestAsync(caller.UserId, identityId, cancellationToken)));

    // ── Tracker issues (TrackerIssueService) ──

    public static Task<Gated<TrackerIssueLookup>> LookupAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, string issueId, Guid? bindingId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerIssueService issues) =>
            Reached(await issues.LookupAsync(caller.UserId, projectId, issueId, bindingId, cancellationToken)));

    public static Task<Gated<TrackerIssueSearch>> SearchAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, string query, Guid? bindingId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerIssueService issues) =>
            Reached(await issues.SearchAsync(caller.UserId, projectId, query, bindingId, cancellationToken)));

    public static Task<Written<TrackerIssueCreated>> FileAsync(
        TcmsAppFactory host,
        ServiceCaller caller,
        Guid projectId,
        TrackerIssueCreateInput input,
        string? idempotencyKey,
        CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (TrackerIssueService issues) =>
            Answer(await issues.FileAsync(
                caller.UserId, projectId, AsSent<TrackerIssueBody>(input), idempotencyKey, cancellationToken)));

    // ── The fake tracker (FakeTrackerAdapter), on a host with Tcms:Integration:Tracker:Fake=true ──

    /// <summary>Forgets every issue, entitlement, broken host and counted call — the Java <c>tracker.reset()</c>.</summary>
    public static void ResetTracker(TcmsAppFactory host) => Fake(host).Reset();

    public static void RegisterIssue(TcmsAppFactory host, TrackerIssue issue) => Fake(host).Register(issue);

    public static void Entitle(TcmsAppFactory host, string accountId, string issueId, bool entitled) =>
        Fake(host).Entitle(accountId, issueId, entitled);

    public static void BreakHost(TcmsAppFactory host, string baseUrl, string message) => Fake(host).BreakHost(baseUrl, message);

    /// <summary>How many calls have reached the fake.</summary>
    public static int TrackerCalls(TcmsAppFactory host) => Fake(host).Calls;

    // ── Notification channels (NotificationChannelService) ──

    public static Task<Gated<IReadOnlyList<NotificationChannel>>> ListChannelsAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (NotificationChannelService channels) =>
            Read(await channels.ListAsync(caller.UserId, projectId, cancellationToken)));

    /// <summary><c>Allowed</c> with a null value is the service's answer for a channel that is not this project's.</summary>
    public static Task<Gated<NotificationChannel>> FindChannelAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (NotificationChannelService channels) =>
            Read(await channels.FindAsync(caller.UserId, projectId, channelId, cancellationToken)));

    public static Task<Gated<IReadOnlyList<NotificationDelivery>>> HistoryAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (NotificationChannelService channels) =>
            Read(await channels.HistoryAsync(caller.UserId, projectId, channelId, cancellationToken)));

    public static Task<Written<NotificationChannel>> CreateChannelAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, NotificationChannelInput input, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (NotificationChannelService channels) =>
            Answer(await channels.CreateAsync(caller.UserId, projectId, AsSent<NotificationChannelBody>(input), cancellationToken)));

    /// <summary>
    /// <c>CreateChannelAsync</c> with one subscription of <paramref name="eventType"/> as written: the contract's input enum cannot
    /// name an event nothing records, so the bound body hands the string to the service as it takes it.
    /// </summary>
    public static Task<Written<NotificationChannel>> CreateChannelWithEventTypeAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, NotificationChannelInput input, string eventType, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (NotificationChannelService channels) =>
            Answer(await channels.CreateAsync(
                caller.UserId,
                projectId,
                AsSent<NotificationChannelBody>(input) with { Subscriptions = [new NotificationSubscriptionBody(eventType, 0)] },
                cancellationToken)));

    public static Task<Written<NotificationChannel>> UpdateChannelAsync(
        TcmsAppFactory host,
        ServiceCaller caller,
        Guid projectId,
        Guid channelId,
        long? expectedVersion,
        NotificationChannelInput input,
        CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (NotificationChannelService channels) =>
            Answer(await channels.UpdateAsync(
                caller.UserId, projectId, channelId, expectedVersion, AsSent<NotificationChannelBody>(input), cancellationToken)));

    public static Task<Written<NotificationChannel>> DeleteChannelAsync(
        TcmsAppFactory host, ServiceCaller caller, Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        InCompanyAsync(host, caller, async (NotificationChannelService channels) =>
            Answer(await channels.DeleteAsync(caller.UserId, projectId, channelId, cancellationToken)));

    /// <summary>
    /// Empty since B6: the notifiers are registered by <c>AddTcmsIntegration</c>, and a stand-in here would be a second claimant of
    /// each type, so both would run.
    /// </summary>
    public static void AddNotifiers(IServiceCollection services) => ArgumentNullException.ThrowIfNull(services);

    private static async Task<TAnswer> InCompanyAsync<TService, TAnswer>(
        TcmsAppFactory host, ServiceCaller caller, Func<TService, Task<TAnswer>> call)
        where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(host);
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(caller.CompanyId);
        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private static FakeTrackerAdapter Fake(TcmsAppFactory host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.Services.GetRequiredService<FakeTrackerAdapter>();
    }

    /// <summary>A generated input as the endpoint would read it off the wire, so an absent member is absent to the service too.</summary>
    private static TBody AsSent<TBody>(object input) =>
        JsonSerializer.Deserialize<TBody>(Serve(input), TcmsJson.Options)
        ?? throw new InvalidOperationException($"{input.GetType().Name} serialized as null.");

    private static string Serve<T>(T value) => JsonSerializer.Serialize(value, TcmsJson.Options);

    private static Reading Reach(ProjectScope.Gate gate) => gate switch
    {
        ProjectScope.Gate.Unreachable => Reading.NotFound,
        ProjectScope.Gate.Denied => Reading.Denied,
        _ => Reading.Allowed,
    };

    private static Gated<T> Read<T>(GatedRead<T> read)
        where T : class =>
        new(Reach(read.Gate), read.Value);

    private static Gated<T> Reached<T>(T? value)
        where T : class =>
        value is null ? new(Reading.NotFound, null) : new(Reading.Allowed, value);

    private static Written<TrackerBinding> Answer(TrackerBindingWrite outcome) => outcome switch
    {
        TrackerBindingWrite.Saved saved => new(Answered.Saved, Serve(saved.View), saved.Created),
        TrackerBindingWrite.Deleted => new(Answered.Deleted),
        TrackerBindingWrite.NotFound => new(Answered.NotFound),
        TrackerBindingWrite.Forbidden => new(Answered.Forbidden),
        TrackerBindingWrite.Invalid invalid => new(Answered.Invalid, InvalidFields: [.. invalid.Errors.Keys]),
        TrackerBindingWrite.Stale => new(Answered.Stale),
        TrackerBindingWrite.Duplicate => new(Answered.Duplicate),
        _ => throw new InvalidOperationException($"An unmapped binding outcome: {outcome.GetType().Name}."),
    };

    private static Written<T> Answer<T>(TrackerIdentityWrite outcome)
        where T : class => outcome switch
        {
            TrackerIdentityWrite.Connected connected => new(Answered.Connected, Serve(connected.View), connected.Created),
            TrackerIdentityWrite.Disconnected => new(Answered.Disconnected),
            TrackerIdentityWrite.Checked done => new(Answered.Checked, Serve(done.Check)),
            TrackerIdentityWrite.NotFound => new(Answered.NotFound),
            TrackerIdentityWrite.Invalid invalid => new(Answered.Invalid, InvalidFields: [.. invalid.Errors.Keys]),
            TrackerIdentityWrite.Stale => new(Answered.Stale),
            _ => throw new InvalidOperationException($"An unmapped identity outcome: {outcome.GetType().Name}."),
        };

    private static Written<TrackerIssueCreated> Answer(TrackerIssueWrite outcome) => outcome switch
    {
        TrackerIssueWrite.Filed filed => new(Answered.Filed, Serve(filed.View), filed.Created),
        TrackerIssueWrite.NotFound => new(Answered.NotFound),
        TrackerIssueWrite.Forbidden => new(Answered.Forbidden),
        TrackerIssueWrite.Invalid invalid => new(Answered.Invalid, InvalidFields: [.. invalid.Errors.Keys]),
        TrackerIssueWrite.NotConnected => new(Answered.NotConnected),
        TrackerIssueWrite.Unavailable => new(Answered.Unavailable),
        _ => throw new InvalidOperationException($"An unmapped filing outcome: {outcome.GetType().Name}."),
    };

    private static Written<NotificationChannel> Answer(NotificationChannelWrite outcome) => outcome switch
    {
        NotificationChannelWrite.Saved saved => new(Answered.Saved, Serve(saved.View), saved.Created),
        NotificationChannelWrite.Deleted => new(Answered.Deleted),
        NotificationChannelWrite.NotFound => new(Answered.NotFound),
        NotificationChannelWrite.Forbidden => new(Answered.Forbidden),
        NotificationChannelWrite.Invalid invalid => new(Answered.Invalid, InvalidFields: [.. invalid.Errors.Keys]),
        NotificationChannelWrite.Conflict => new(Answered.Conflict),
        _ => throw new InvalidOperationException($"An unmapped channel outcome: {outcome.GetType().Name}."),
    };
}
