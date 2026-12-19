using Tcms.Billing;
using Tcms.Crm;
using Tcms.Documentation;
using Tcms.Execution;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Integration;
using Tcms.Project;
using Tcms.Provisioning;
using Tcms.Reporting;
using Tcms.Repository;
using Tcms.Staffing;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Time;
using Tcms.Tracker;

namespace Tcms.Server.Seeding;

public static class SeedingServiceCollectionExtensions
{
    /// <summary>Adds the modules <c>seed-demo-data</c> writes through and the seeders. The caller supplies the connection string.</summary>
    public static IServiceCollection AddSeeding(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddTcmsHttp();
        services.AddTcmsTelemetry(configuration);
        services.AddTcmsTenancy();
        services.AddTcmsStorage();
        services.AddTcmsProject();
        services.AddTcmsIdentity();
        services.AddTcmsRepository(configuration);
        services.AddTcmsExecution();
        services.AddTcmsDocumentation();
        services.AddTcmsIntegration(configuration);
        services.AddTcmsTracker();
        services.AddTcmsReporting(configuration);
        services.AddTcmsCrm();
        services.AddTcmsTime();
        services.AddTcmsStaffing();
        services.AddTcmsBilling();
        services.AddTcmsProvisioning();

        services.AddSingleton<DemoDataSeeder>();
        services.AddSingleton<SeedDemoDataCommand>();
        services.AddScoped<IDemoStore, DemoStore>();
        services.AddScoped<DemoCompanySeeder>();
        services.AddScoped<IDemoProjectSeeder, DemoProjectSeeder>();
        services.AddScoped<DemoRepositorySeeder>();
        services.AddScoped<DemoLifecycleSeeder>();
        services.AddScoped<DemoExecutionSeeder>();
        services.AddScoped<DemoPlanSeeder>();
        services.AddScoped<DemoRunSeeder>();
        services.AddScoped<DemoAutomationSeeder>();
        services.AddScoped<DemoWorkspaceSeeder>();
        services.AddScoped<DemoDocumentSeeder>();
        services.AddScoped<DemoBoardSeeder>();
        services.AddScoped<DemoStaffingSeeder>();
        services.AddScoped<DemoTimeSeeder>();
        services.AddScoped<DemoBillingSeeder>();
        services.AddScoped<DemoIntegrationSeeder>();
        return services;
    }
}
