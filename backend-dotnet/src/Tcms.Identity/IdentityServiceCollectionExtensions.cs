using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Identity.Pending;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Identity;

public static class IdentityServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>identity</c> module's mappings (people, memberships, invitations, identity providers, roles, grants,
    /// teams and API tokens) to <c>TcmsDbContext</c>'s model, its core services (plan 026 B2: the catalogue, the
    /// permission evaluator, the account, membership and grant repositories, the reach question), and its implementations
    /// of the ports <c>Tcms.Project</c> declares.
    /// </summary>
    /// <remarks>
    /// The evaluator is scoped: it memoizes for the scope, which is the Java's transaction. Two stand-ins remain:
    /// <see cref="ISocialIdentityService"/>'s answers <see cref="NotImplementedException"/> ("B4") and
    /// <see cref="IInvitationService"/>'s ("B5"), each replaced by the task that ports it.
    /// </remarks>
    public static IServiceCollection AddTcmsIdentity(this IServiceCollection services)
    {
        services.RegisterModule(typeof(IdentityServiceCollectionExtensions).Assembly);
        services.TryAddSingleton<IPermissionCatalogue>(PermissionCatalogue.Default);
        services.TryAddSingleton<PasswordPolicy>();
        services.TryAddScoped<IPermissionEvaluator, PermissionEvaluator>();
        services.TryAddScoped<IAppUserRepository, AppUserRepository>();
        services.TryAddScoped<ICompanyMembershipRepository, CompanyMembershipRepository>();
        services.TryAddScoped<IRoleAssignmentRepository, RoleAssignmentRepository>();
        services.TryAddScoped<IAdminDirectory, AdminDirectory>();
        services.TryAddScoped<IProjectAccess, IdentityProjectAccess>();
        services.TryAddScoped<IPeopleDirectory, IdentityPeopleDirectory>();
        services.TryAddScoped<ITeamDirectory, IdentityTeamDirectory>();
        services.TryAddScoped<IProjectMemberDirectory, IdentityProjectMemberDirectory>();
        services.TryAddScoped<ISocialIdentityService, PendingSocialIdentityService>();
        services.TryAddScoped<IInvitationService, PendingInvitationService>();
        return services;
    }
}
