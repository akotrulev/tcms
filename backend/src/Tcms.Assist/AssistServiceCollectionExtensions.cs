using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tcms.Tenancy;

namespace Tcms.Assist;

public static class AssistServiceCollectionExtensions
{
    /// <summary>
    /// Adds <c>Tcms.Assist</c>: its three mappings on <c>TcmsDbContext</c>'s model and <see cref="AssistOptions"/>, bound from
    /// <c>Tcms:Assist</c> and validated on start; the server agent's settings and the in-app assistant's sessions. Expects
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
        return services;
    }
}
