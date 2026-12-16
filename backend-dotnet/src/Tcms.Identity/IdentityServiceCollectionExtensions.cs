using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Identity.Pending;
using Tcms.Tenancy;

namespace Tcms.Identity;

public static class IdentityServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>identity</c> module's mappings (people, memberships, invitations, identity providers, roles, grants, teams and API tokens) to <c>TcmsDbContext</c>'s model.
    /// </summary>
    /// <remarks>
    /// The services are plan 026 Q1's <c>Pending*</c> stand-ins, each answering <see cref="NotImplementedException"/>
    /// ("B2"), so the acceptance tests resolve them today; B2 replaces each registration with its port. Plan 026 Q2 added
    /// <see cref="ISocialIdentityService"/>'s, answering "B4"; Q3 added <see cref="IInvitationService"/>'s, answering "B5".
    /// </remarks>
    public static IServiceCollection AddTcmsIdentity(this IServiceCollection services)
    {
        services.RegisterModule(typeof(IdentityServiceCollectionExtensions).Assembly);
        services.TryAddSingleton<IPermissionCatalogue, PendingPermissionCatalogue>();
        services.TryAddScoped<IPermissionEvaluator, PendingPermissionEvaluator>();
        services.TryAddScoped<IAppUserRepository, PendingAppUserRepository>();
        services.TryAddScoped<ICompanyMembershipRepository, PendingCompanyMembershipRepository>();
        services.TryAddScoped<IRoleAssignmentRepository, PendingRoleAssignmentRepository>();
        services.TryAddScoped<IAdminDirectory, PendingAdminDirectory>();
        services.TryAddScoped<ISocialIdentityService, PendingSocialIdentityService>();
        services.TryAddScoped<IInvitationService, PendingInvitationService>();
        return services;
    }
}
