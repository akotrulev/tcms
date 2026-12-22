using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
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
    /// The evaluator is scoped: it memoizes for the scope, which is the Java's transaction. Plan 026 B5: invitations
    /// (<see cref="InvitationOptions"/> from <c>Tcms:Invitation</c>, <see cref="MailOptions"/> from <c>Tcms:Mail</c> — a blank
    /// host selects the unconfigured mailer), the people, grant, member and audit-log services. Plan 034 adds project
    /// invitations, project CI credentials and <see cref="IProjectManagers"/>; plan 035 the storage reads, which need
    /// <c>AddTcmsStorage()</c> beside this.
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
        services.TryAddScoped<AdminDirectory>();
        services.TryAddScoped<IAdminDirectory>(provider => provider.GetRequiredService<AdminDirectory>());
        services.TryAddScoped<IProjectAccess, IdentityProjectAccess>();
        services.TryAddScoped<IPeopleDirectory, IdentityPeopleDirectory>();
        services.TryAddScoped<ITeamDirectory, IdentityTeamDirectory>();
        services.TryAddScoped<ProjectMembershipService>();
        services.TryAddScoped<IProjectMemberDirectory>(provider => provider.GetRequiredService<ProjectMembershipService>());
        services.TryAddScoped<IFederatedAccounts, FederatedAccounts>();
        services.TryAddScoped<IFederatedIdentityService, FederatedIdentityService>();
        services.TryAddScoped<ISocialIdentityService, SocialIdentityService>();
        services.TryAddScoped<IdentityProviderService>();
        services.AddOptions<InvitationOptions>().BindConfiguration(InvitationOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<InvitationOptions>, InvitationOptionsValidator>();
        services.AddOptions<MailOptions>().BindConfiguration(MailOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<MailOptions>, MailOptionsValidator>();
        services.TryAddSingleton<SmtpInvitationMailer>();
        services.TryAddSingleton<UnconfiguredInvitationMailer>();
        services.TryAddSingleton<IInvitationMailer>(provider =>
            provider.GetRequiredService<IOptions<MailOptions>>().Value.IsConfigured
                ? provider.GetRequiredService<SmtpInvitationMailer>()
                : provider.GetRequiredService<UnconfiguredInvitationMailer>());
        services.TryAddScoped<InvitationService>();
        services.TryAddScoped<IInvitationService>(provider => provider.GetRequiredService<InvitationService>());
        services.TryAddScoped<MembershipInviteService>();
        services.TryAddScoped<IMembershipInviteService>(provider => provider.GetRequiredService<MembershipInviteService>());
        services.TryAddScoped<MembershipRemovalService>();
        services.TryAddScoped<RoleGrantService>();
        services.TryAddScoped<IRoleGrantService>(provider => provider.GetRequiredService<RoleGrantService>());
        services.TryAddScoped<IProjectManagers>(provider => provider.GetRequiredService<RoleGrantService>());
        services.TryAddScoped<ProjectInviteService>();
        services.TryAddScoped<GranteeLookupService>();
        services.TryAddScoped<AuditLogService>();
        services.TryAddScoped<TeamWriteService>();
        services.TryAddScoped<ITeamWriteService>(provider => provider.GetRequiredService<TeamWriteService>());
        services.TryAddScoped<OrgChartService>();
        services.TryAddScoped<CompanyModuleService>();
        services.TryAddScoped<ApiTokenService>();
        services.TryAddScoped<IApiTokenService>(provider => provider.GetRequiredService<ApiTokenService>());
        services.TryAddScoped<AssistantService>();
        services.TryAddScoped<IAiTokens, AiTokens>();
        services.TryAddScoped<ProjectCiCredentialService>();
        services.TryAddScoped<StorageUsageService>();
        return services;
    }
}
