using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Identity;

public static class IdentityServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>identity</c> module's mappings (people, memberships, invitations, identity providers, roles, grants, teams and API tokens) to <c>TcmsDbContext</c>'s model.
    /// </summary>
    public static IServiceCollection AddTcmsIdentity(this IServiceCollection services)
    {
        services.RegisterModule(typeof(IdentityServiceCollectionExtensions).Assembly);
        return services;
    }
}
