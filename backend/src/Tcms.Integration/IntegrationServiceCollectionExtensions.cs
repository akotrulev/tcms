using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Integration.GitHub;
using Tcms.Integration.Notifications;
using Tcms.Integration.Tracker;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Integration;

public static class IntegrationServiceCollectionExtensions
{
    private const string FakeTracker = "Tcms:Integration:Tracker:Fake";

    /// <summary>
    /// Adds the Java <c>integration</c> module: its six mappings, the credential cipher under <c>Tcms:Integration:SecretKey</c>
    /// (required, validated on start), the outbound guard and its two named clients, the tracker integration, which answers
    /// <c>Tcms.Project</c>'s <see cref="ITrackerBindingDirectory"/>, the notification channels with their outbox notifiers, and GitHub's webhooks.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">Read once, now, for <c>Tcms:Integration:Tracker:Fake</c> (plan 029 D4): on, the fault-driving
    /// fake is the only tracker; off or absent, the Jira and Azure DevOps adapters are.</param>
    public static IServiceCollection AddTcmsIntegration(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.RegisterModule(typeof(IntegrationServiceCollectionExtensions).Assembly);
        services.AddOptions<IntegrationOptions>().BindConfiguration(IntegrationOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<IntegrationOptions>, IntegrationOptionsValidator>();
        services.AddOptions<OutboundOptions>().BindConfiguration(OutboundOptions.SectionName);
        services.AddSingleton(provider => new SecretCipher(provider.GetRequiredService<IOptions<IntegrationOptions>>().Value.SecretKey));
        services.AddSingleton<OutboundUrlGuard>();
        AddOutboundClients(services);
        AddTracker(services, configuration?.GetValue<bool>(FakeTracker) == true);
        services.AddNotifications();
        AddGitHub(services);
        return services;
    }

    /// <summary>
    /// No client logs its requests: the default logger writes the URL, and a webhook's URL is its credential. The webhook client
    /// also makes no client span of its own (no propagator, no <c>DiagnosticsHandler</c>): <c>url.full</c> would carry the path.
    /// </summary>
    private static void AddOutboundClients(IServiceCollection services)
    {
        services.AddHttpClient(OutboundHttp.Tracker, client =>
            {
                client.Timeout = OutboundHttp.ResponseTimeout;
                client.MaxResponseContentBufferSize = OutboundHttp.MaxResponseBytes;
            })
            .ConfigurePrimaryHttpMessageHandler(() => OutboundHttp.Handler(followRedirects: false))
            .RemoveAllLoggers();
        services.AddHttpClient(OutboundHttp.Webhook, client =>
            {
                client.Timeout = OutboundHttp.ResponseTimeout;
                client.MaxResponseContentBufferSize = OutboundHttp.MaxResponseBytes;
            })
            .ConfigurePrimaryHttpMessageHandler(OutboundHttp.WebhookHandler)
            .RemoveAllLoggers();
    }

    /// <summary>GitHub's webhooks (plan 038): the Manager's connection service, and the receiver the public delivery route calls.</summary>
    private static void AddGitHub(IServiceCollection services)
    {
        services.AddScoped<GitHubConnectionService>();
        services.AddSingleton<GitHubDeliveryReceiver>();
    }

    private static void AddTracker(IServiceCollection services, bool fake)
    {
        if (fake)
        {
            services.AddSingleton<FakeTrackerAdapter>();
            services.AddSingleton<ITrackerPort>(provider => provider.GetRequiredService<FakeTrackerAdapter>());
        }
        else
        {
            services.AddScoped<TrackerClient>();
            services.AddScoped<ITrackerPort, JiraAdapter>();
            services.AddScoped<ITrackerPort, AzureDevOpsAdapter>();
        }

        services.AddSingleton<TrackerCache>();
        services.AddScoped<TrackerAdapters>();
        services.AddScoped<ProjectScope>();
        services.AddScoped<TrackerBindingService>();
        services.AddScoped<TrackerIdentityService>();
        services.AddScoped<TrackerIssueService>();
        services.AddScoped<ITrackerBindingDirectory, TrackerBindings>();
    }
}
