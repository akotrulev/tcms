using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Auth;

public static class AuthServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>auth</c> module's mappings (<c>sso_login_attempt</c>, <c>social_login_attempt</c>) to <c>TcmsDbContext</c>'s model.
    /// </summary>
    public static IServiceCollection AddTcmsAuth(this IServiceCollection services)
    {
        services.RegisterModule(typeof(AuthServiceCollectionExtensions).Assembly);
        return services;
    }
}
