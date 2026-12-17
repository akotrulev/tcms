using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tcms.Identity.Pending;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Identity;

public static class IdentityServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>identity</c> module's mappings (people, memberships, invitations, identity providers, roles, grants,
    /// teams and API tokens) to <c>TcmsDbContext</c>'s model, its core services (plan 026 B2: the catalogue, the
    /// permission evaluator, the account, membership and grant repositories, the reach question; plan 026 B3: the password
    /// hasher and <see cref="ApiTokenOptions"/> from <c>Tcms:ApiToken</c>, validated on start; plan 026 B4: the provider
    /// secrets under <see cref="ProviderSecretOptions"/> — <c>Tcms:Auth:ProviderSecretKey</c>, required, validated on start —
    /// the federated and social identity policies and provider administration), and its implementations of the ports
    /// <c>Tcms.Project</c> declares.
    /// </summary>
    /// <remarks>
    /// The evaluator is scoped: it memoizes for the scope, which is the Java's transaction. One stand-in remains:
    /// <see cref="IInvitationService"/>'s answers <see cref="NotImplementedException"/> ("B5"), replaced by the task that
    /// ports it.
    /// </remarks>
    public static IServiceCollection AddTcmsIdentity(this IServiceCollection services)
    {
        services.RegisterModule(typeof(IdentityServiceCollectionExtensions).Assembly);
        services.TryAddSingleton<IPermissionCatalogue>(PermissionCatalogue.Default);
        services.TryAddSingleton<PasswordPolicy>();
        services.TryAddSingleton<PasswordHasher>();
        services.AddOptions<ApiTokenOptions>().BindConfiguration(ApiTokenOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<ApiTokenOptions>, ApiTokenOptionsValidator>();
        services.AddOptions<ProviderSecretOptions>().BindConfiguration(ProviderSecretOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<ProviderSecretOptions>, ProviderSecretOptionsValidator>();
        services.TryAddSingleton<ProviderSecrets>();
        services.TryAddScoped<IPermissionEvaluator, PermissionEvaluator>();
        services.TryAddScoped<IAppUserRepository, AppUserRepository>();
        services.TryAddScoped<ICompanyMembershipRepository, CompanyMembershipRepository>();
        services.TryAddScoped<IRoleAssignmentRepository, RoleAssignmentRepository>();
        services.TryAddScoped<IAdminDirectory, AdminDirectory>();
        services.TryAddScoped<IProjectAccess, IdentityProjectAccess>();
        services.TryAddScoped<IPeopleDirectory, IdentityPeopleDirectory>();
        services.TryAddScoped<ITeamDirectory, IdentityTeamDirectory>();
        services.TryAddScoped<IProjectMemberDirectory, IdentityProjectMemberDirectory>();
        services.TryAddScoped<IFederatedAccounts, FederatedAccounts>();
        services.TryAddScoped<IFederatedIdentityService, FederatedIdentityService>();
        services.TryAddScoped<ISocialIdentityService, SocialIdentityService>();
        services.TryAddScoped<IdentityProviderService>();
        services.TryAddScoped<IInvitationService, PendingInvitationService>();
        return services;
    }
}
