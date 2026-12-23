using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tcms.Assist.Jobs;
using Tcms.Tenancy;

namespace Tcms.Assist;

public static class AssistServiceCollectionExtensions
{
    /// <summary>
    /// Adds <c>Tcms.Assist</c>: its three mappings on <c>TcmsDbContext</c>'s model and <see cref="AssistOptions"/>, bound from
    /// <c>Tcms:Assist</c> and validated on start; the server agent's settings, the in-app assistant's sessions and the AI jobs. Expects
    /// <c>AddTcmsIdentity()</c>, which implements the ports those ask, and <c>AddTcmsAuth()</c> for the credential.
    /// </summary>
    public static IServiceCollection AddTcmsAssist(this IServiceCollection services)
    {
        services.RegisterModule(typeof(AssistServiceCollectionExtensions).Assembly);
        services.AddOptions<AssistOptions>().BindConfiguration(AssistOptions.SectionName).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AssistOptions>, AssistOptionsValidator>());
        services.TryAddSingleton<ServerAgentKeys>();
        services.TryAddScoped<ServerAgentService>();
        services.TryAddScoped<AssistantSessionService>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAiJobKind, AgentCheckJobKind>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAiJobKind, SortIssuesKind>());
        services.AddOutboxHandler<SortingSignal, SortRequestedHandler>(OutboxEvents.IssueSortRequested);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAiJobKind, WritePackJob>());
        services.AddOutboxHandler<PackWriteRequested, WritePackRequestedHandler>(OutboxEvents.PackWriteRequested);
        services.AddOutboxHandler<PackWriteCancelled, WritePackCancelledHandler>(OutboxEvents.PackWriteCancelled);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAiJobKind, SuggestCasesJob>());
        services.TryAddScoped<CaseSuggestionIssues>();
        services.TryAddScoped<CaseSuggestionRequestService>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAiJobKind, RefineStoryJob>());
        services.TryAddScoped<RefinableIssues>();
        services.TryAddScoped<RefinementRequests>();
        services.TryAddScoped<AiJobKinds>();
        services.TryAddScoped<IAiJobs, AiJobQueue>();
        services.TryAddScoped<AiJobReader>();
        services.TryAddScoped<AiJobRuns>();
        services.TryAddScoped<AiJobService>();
        services.TryAddScoped<ServerAgentClaim>();
        services.TryAddScoped<AiJobReporting>();
        services.TryAddSingleton<ClaimRotation>();
        services.TryAddSingleton<GatewayClaim>();
        services.TryAddSingleton<GatewayReport>();
        services.TryAddSingleton<IDigestQueue, DigestQueue>();
        return services;
    }
}
