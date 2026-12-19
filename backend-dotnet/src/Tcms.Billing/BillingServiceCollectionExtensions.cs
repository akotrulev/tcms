using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Billing;

public static class BillingServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>billing</c> module: its seven mappings on <c>TcmsDbContext</c>'s model and its services. The
    /// <c>IProjectAccess</c>, <c>IPeopleDirectory</c> and <c>IRoleAssignmentRepository</c> it consumes are <c>Tcms.Identity</c>'s,
    /// the <c>IClientDirectory</c> <c>Tcms.Crm</c>'s.
    /// </summary>
    public static IServiceCollection AddTcmsBilling(this IServiceCollection services)
    {
        services.RegisterModule(typeof(BillingServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<ApprovedTimeFacts>();
        services.AddScoped<IssueSubjectFacts>();
        services.AddScoped<RoleNames>();
        services.AddScoped<PersonRoles>();
        services.AddScoped<EntryLabels>();
        services.AddScoped<RateCardService>();
        services.AddScoped<IRateCardService>(provider => provider.GetRequiredService<RateCardService>());
        services.AddScoped<BudgetService>();
        services.AddScoped<IBudgetService>(provider => provider.GetRequiredService<BudgetService>());
        services.AddScoped<ExpenseService>();
        services.AddScoped<IExpenseService>(provider => provider.GetRequiredService<ExpenseService>());
        services.AddScoped<InvoiceReader>();
        services.AddScoped<InvoiceService>();
        services.AddScoped<IInvoiceService>(provider => provider.GetRequiredService<InvoiceService>());
        services.AddScoped<BillingSummaryService>();
        services.AddScoped<ClientBillingService>();
        return services;
    }
}
