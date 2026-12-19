using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Tenancy;

namespace Tcms.Provisioning;

public static class ProvisioningServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>provisioning</c> module. It owns no table, but its assembly is registered as a model module like
    /// every other module's, so a mapping it declares later joins <c>TcmsDbContext</c>'s model without a change here. The four
    /// operator verbs are singletons behind <see cref="OperatorCommandRunner"/>; their services are scoped to the company or
    /// instance scope each command opens (plan 026 B9).
    /// </summary>
    public static IServiceCollection AddTcmsProvisioning(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ProvisioningServiceCollectionExtensions).Assembly);
        services.AddSingleton<CompanyLookup>();
        services.AddSingleton<ICompanyProvisioning, CompanyProvisioning>();
        services.AddSingleton<IOperatorCommand, ProvisionCompanyCommand>();
        services.AddSingleton<IOperatorCommand, GrantInstanceAdminCommand>();
        services.AddSingleton<IOperatorCommand, IssueInvitationCommand>();
        services.AddSingleton<IOperatorCommand, ExportCompanyCommand>();
        services.AddSingleton(provider => new OperatorCommandRunner(
            provider.GetServices<IOperatorCommand>(), provider.GetRequiredService<ILogger<OperatorCommandRunner>>()));
        services.AddScoped<CompanyProvisioningService>();
        services.AddScoped<GrantInstanceAdminService>();
        services.AddScoped<IssueInvitationService>();
        services.AddScoped<ExportCompanyService>();
        services.AddScoped<ExportBlobs>();
        return services;
    }
}
