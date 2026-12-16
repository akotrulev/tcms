using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Auth.Pending;
using Tcms.Tenancy;

namespace Tcms.Auth;

public static class AuthServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>auth</c> module's mappings (<c>sso_login_attempt</c>, <c>social_login_attempt</c>) to <c>TcmsDbContext</c>'s model.
    /// </summary>
    /// <remarks>
    /// The services are plan 026 Q2's <c>Pending*</c> stand-ins, each answering <see cref="NotImplementedException"/>
    /// ("B4"), so the acceptance tests resolve them today; B4 replaces each registration with its port.
    /// </remarks>
    public static IServiceCollection AddTcmsAuth(this IServiceCollection services)
    {
        services.RegisterModule(typeof(AuthServiceCollectionExtensions).Assembly);
        services.TryAddScoped<ISocialLoginService, PendingSocialLoginService>();
        services.TryAddScoped<ISsoLoginAttemptPurge, PendingSsoLoginAttemptPurge>();
        return services;
    }
}
