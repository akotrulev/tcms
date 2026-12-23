using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Tcms.Project;
using Tcms.Repository.Attachments;
using Tcms.Repository.Bulk;
using Tcms.Repository.Cases;
using Tcms.Repository.Conditions;
using Tcms.Repository.Features;
using Tcms.Repository.Dashboard;
using Tcms.Repository.Health;
using Tcms.Repository.Lifecycle;
using Tcms.Repository.Proposals;
using Tcms.Repository.Suites;
using Tcms.Tenancy;

namespace Tcms.Repository;

public static class RepositoryServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>repository</c> module: its nineteen mappings on <c>TcmsDbContext</c>'s model and the case and suite
    /// <see cref="IReviewSubjectDirectory"/> implementations <c>Tcms.Project</c> resolves as <c>IEnumerable&lt;T&gt;</c>.
    /// </summary>
    /// <param name="services">The collection.</param>
    /// <param name="configuration">
    /// Read once, now, for <c>Tcms:CaseHealth:Enabled</c> (default <c>true</c>): the hourly <see cref="CaseHealthJob"/> and the two handlers of
    /// <c>execution.results_changed</c> and <c>documentation.links_changed</c> exist only when it is on, as the Java beans did. Null reads as on.
    /// </param>
    public static IServiceCollection AddTcmsRepository(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.RegisterModule(typeof(RepositoryServiceCollectionExtensions).Assembly);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, CaseReviewSubjects>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, SuiteReviewSubjects>());
        services.AddScoped<ProjectScope>();
        services.AddScoped<ConditionLibrary>();
        services.AddScoped<ConditionService>();
        services.AddScoped<IConditionService>(provider => provider.GetRequiredService<ConditionService>());
        services.AddScoped<SuiteMembership>();
        services.AddScoped<SuiteMembershipWriter>();
        services.AddScoped<SuiteConditions>();
        services.AddScoped<SuiteVersions>();
        services.AddScoped<SuiteService>();
        services.AddScoped<SuiteWriteService>();
        services.AddScoped<ISuiteWriteService>(provider => provider.GetRequiredService<SuiteWriteService>());
        services.AddScoped<SuiteStatusService>();
        services.AddScoped<ISuiteStatusService>(provider => provider.GetRequiredService<SuiteStatusService>());
        services.AddScoped<CaseVersions>();
        services.AddScoped<CaseSteps>();
        services.AddScoped<CaseTags>();
        services.AddScoped<CaseContentWriter>();
        services.AddScoped<CaseCreateService>();
        services.AddScoped<ICaseCreateService>(provider => provider.GetRequiredService<CaseCreateService>());
        services.AddScoped<CaseUpdateService>();
        services.AddScoped<CaseDeleteService>();
        services.AddScoped<CaseStatusService>();
        services.AddScoped<ICaseStatusService>(provider => provider.GetRequiredService<CaseStatusService>());
        services.AddScoped<CaseBulkService>();
        services.AddScoped<CaseQuarantineService>();
        services.AddScoped<CaseDraftService>();
        services.AddScoped<CaseCloneService>();
        services.AddScoped<CaseAttachmentService>();
        services.AddScoped<ProposalClaims>();
        services.AddScoped<ProposalIssues>();
        services.AddScoped<AiProposalService>();
        services.AddScoped<IAiProposalService>(provider => provider.GetRequiredService<AiProposalService>());
        services.AddScoped<AiProposalDecisionService>();
        services.AddScoped<CaseOwners>();
        services.AddScoped<CaseClassifications>();
        services.AddScoped<CaseSummaries>();
        services.AddScoped<CaseConditions>();
        services.AddScoped<CaseRenderer>();
        services.AddScoped<CaseSearch>();
        services.AddScoped<CaseService>();
        services.AddScoped<CaseDetailService>();
        services.AddScoped<CaseVersionService>();
        services.AddScoped<TagService>();
        services.AddScoped<StepSuggestionService>();
        services.AddScoped<CrossProjectSearchService>();
        services.AddScoped<FeatureImportService>();
        services.AddScoped<GherkinBackfill>();
        services.AddScoped<IGherkinBackfill>(provider => provider.GetRequiredService<GherkinBackfill>());
        services.AddScoped<ICaseHealthRecompute, CaseHealthRecomputeService>();
        services.AddScoped<IExecutionFacts, ExecutionFacts>();
        services.AddScoped<IApprovalFacts, ApprovalFacts>();
        services.AddScoped<IConditionDrift, ConditionDrift>();
        services.AddScoped<ISpecLinkage, SpecLinkage>();
        services.AddScoped<IOwnerStanding, OwnerStanding>();
        services.AddScoped<ICaseCompleteness, CaseCompleteness>();
        services.AddScoped<DocumentationFacts>();
        services.AddScoped<DashboardTallies>();
        services.AddScoped<DashboardService>();
        services.AddOptions<CaseHealthOptions>().BindConfiguration(CaseHealthOptions.SectionName).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<CaseHealthOptions>, CaseHealthOptionsValidator>());
        if (configuration?.GetValue(CaseHealthOptions.EnabledKey, true) ?? true)
        {
            services.AddSingleton<ICaseHealthPass, CaseHealthPass>();
            services.AddHostedService<CaseHealthJob>();
            services.AddOutboxHandler<RecomputeRequest, HealthRecomputeOnResultsChanged>(OutboxEvents.ResultsChanged);
            services.AddOutboxHandler<RecomputeRequest, HealthRecomputeOnLinksChanged>(OutboxEvents.DocLinksChanged);
        }

        return services;
    }
}
