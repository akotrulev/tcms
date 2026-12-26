using Microsoft.Extensions.Options;
using Tcms.Assist;
using Tcms.Auth;
using Tcms.Auth.Ldap;
using Tcms.Auth.Social;
using Tcms.Auth.Sso;
using Tcms.Billing;
using Tcms.Crm;
using Tcms.Documentation;
using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Attachments;
using Tcms.Documentation.Links;
using Tcms.Documentation.Pages;
using Tcms.Documentation.Plans;
using Tcms.Execution.Ingestion;
using Tcms.Execution.Mappings;
using Tcms.Execution;
using Tcms.Execution.Attachments;
using Tcms.Execution.Defects;
using Tcms.Execution.History;
using Tcms.Execution.Plans;
using Tcms.Execution.Runs;
using Tcms.Execution.Schedules;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Integration;
using Tcms.Integration.GitHub;
using Tcms.Integration.Notifications;
using Tcms.Integration.Tracker;
using Tcms.Project;
using Tcms.Provisioning;
using Tcms.Reporting;
using Tcms.Reporting.Analytics;
using Tcms.Repository;
using Tcms.Repository.Attachments;
using Tcms.Repository.Cases;
using Tcms.Repository.Conditions;
using Tcms.Repository.Dashboard;
using Tcms.Repository.Features;
using Tcms.Repository.Proposals;
using Tcms.Repository.Suites;
using Tcms.Server.Verbs;
using Tcms.Staffing;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Time;
using Tcms.Tracker;
using Tcms.Tracker.Agent;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Comments;
using Tcms.Tracker.DocLinks;
using Tcms.Tracker.Imports;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Refinement;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Cases;
using Tcms.Tracker.Releases.Proof;
using Tcms.Tracker.Releases.Findings;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;
using Tcms.Tracker.Sorting;
using Tcms.Tracker.Workflow;
using Tcms.Work;
using Tcms.Work.Home;

namespace Tcms.Server;

/// <summary>
/// The composition root: the services, the middleware and the endpoint table, built and not started —
/// so a test can read the endpoint table without Kestrel.
/// </summary>
public static class TcmsApp
{
    /// <summary>The contract's <c>servers</c> url. Its paths do not repeat it.</summary>
    public const string ApiPrefix = "/api/v1";

    /// <remarks>
    /// The framework logs at <c>Warning</c>: its request lines carry the URL as sent, and a URL here can be a credential
    /// (an invitation token, an OAuth code). Naming a narrower category in configuration is how to see them.
    /// </remarks>
    public static async Task<WebApplication> BuildAsync(string[] args, CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.Services.AddTcmsHttp();
        builder.Services.AddTcmsTelemetry(builder.Configuration);
        builder.Services.AddTcmsRefusals();
        builder.Services.AddOptions<TcmsConnectionStrings>()
            .BindConfiguration(TcmsConnectionStrings.SectionName)
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<TcmsConnectionStrings>>(ConnectionStringValidator.App);
        builder.Services.AddTcmsTenancy();
        builder.Services.AddTcmsStorage();
        builder.Services.AddTcmsProject();
        builder.Services.AddTcmsIdentity();
        builder.Services.AddTcmsAuth();
        builder.Services.AddTcmsAssist();
        builder.Services.AddTcmsRepository(builder.Configuration);
        builder.Services.AddTcmsExecution();
        builder.Services.AddTcmsDocumentation();
        builder.Services.AddTcmsIntegration(builder.Configuration);
        builder.Services.AddTcmsTracker();
        builder.Services.AddTcmsWork();
        builder.Services.AddTcmsReporting(builder.Configuration);
        builder.Services.AddTcmsCrm();
        builder.Services.AddTcmsTime();
        builder.Services.AddTcmsStaffing();
        builder.Services.AddTcmsBilling();
        builder.Services.AddTcmsProvisioning();
        builder.Services.AddScoped<IGherkinSourceMigration, MigrateGherkinSourceVerb>();
        builder.Services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>(DatabaseHealthCheck.Name, tags: [HealthEndpoint.ReadinessTag]);

        var app = builder.Build();
        app.UseTcmsResponseHeaders();
        app.UseTcmsRefusals();
        app.UseTcmsAuth();
        app.UseTcmsRequestConnection();
        app.MapTcmsHealth();
        app.MapGroup(ApiPrefix)
            .MapAuthEndpoints()
            .MapMeEndpoints()
            .MapSsoEndpoints()
            .MapLdapEndpoints()
            .MapSocialEndpoints()
            .MapIdentityProviderEndpoints()
            .MapInvitationEndpoints()
            .MapAdminEndpoints()
            .MapProjectInvitationEndpoints()
            .MapProjectCiCredentialEndpoints()
            .MapGranteeEndpoints()
            .MapProjectEndpoints()
            .MapProjectSettingsEndpoints()
            .MapProjectRepoEndpoints()
            .MapReviewEndpoints()
            .MapProjectMemberEndpoints()
            .MapAuditLogEndpoints()
            .MapStorageUsageEndpoints()
            .MapCompanyModuleEndpoints()
            .MapTeamEndpoints()
            .MapOrgChartEndpoints()
            .MapApiTokenEndpoints()
            .MapAssistantEndpoints()
            .MapAssistEndpoints()
            .MapSuiteEndpoints()
            .MapConditionEndpoints()
            .MapCaseEndpoints()
            .MapCaseAttachmentEndpoints(app.Services.GetRequiredService<IOptions<StorageOptions>>().Value)
            .MapAiProposalEndpoints()
            .MapCrossProjectSearchEndpoints()
            .MapTagEndpoints()
            .MapStepSuggestionEndpoints()
            .MapDashboardEndpoints()
            .MapFeatureImportEndpoints()
            .MapPlanEndpoints()
            .MapCaseHistoryEndpoints()
            .MapSuiteHistoryEndpoints()
            .MapRunEndpoints()
            .MapEvidenceEndpoints(app.Services.GetRequiredService<IOptions<StorageOptions>>().Value)
            .MapIngestionEndpoints()
            .MapAutomationMappingEndpoints()
            .MapRunScheduleEndpoints()
            .MapDefectLinkEndpoints()
            .MapConfigurationEndpoints()
            .MapDocPageEndpoints()
            .MapExternalLinkEndpoints()
            .MapIssueLinkEndpoints()
            .MapPlanDocumentEndpoints()
            .MapArtifactEndpoints()
            .MapArtifactFileEndpoints(app.Services.GetRequiredService<IOptions<StorageOptions>>().Value)
            .MapDocPageAttachmentEndpoints(app.Services.GetRequiredService<IOptions<StorageOptions>>().Value)
            .MapTrackerBindingEndpoints()
            .MapGitHubConnectionEndpoints()
            .MapGitHubHookEndpoints()
            .MapTrackerIdentityEndpoints()
            .MapTrackerIssueEndpoints()
            .MapNotificationChannelEndpoints()
            .MapIssueEndpoints()
            .MapIssueNeedEndpoints()
            .MapRefinementEndpoints()
            .MapIssueSearchEndpoints()
            .MapSortingEndpoints()
            .MapWorkflowEndpoints()
            .MapTransitionEndpoints()
            .MapCommentEndpoints()
            .MapUploadEndpoints(app.Services.GetRequiredService<IOptions<StorageOptions>>().Value)
            .MapIssueAttachmentEndpoints()
            .MapUploadLinkEndpoints(app.Services.GetRequiredService<IOptions<StorageOptions>>().Value)
            .MapWatcherEndpoints()
            .MapDocLinkEndpoints()
            .MapAgentContextEndpoints()
            .MapBoardConfigEndpoints()
            .MapLabelEndpoints()
            .MapBoardCardEndpoints()
            .MapBacklogEndpoints()
            .MapRankEndpoints()
            .MapReleaseEndpoints()
            .MapReleaseCutEndpoints()
            .MapReleaseCaseEndpoints()
            .MapReleaseProofEndpoints()
            .MapReleaseAreaEndpoints()
            .MapTestVerdictEndpoints()
            .MapPackEndpoints()
            .MapRunbookEndpoints().MapRunbookRunEndpoints()
            .MapFindingEndpoints()
            .MapReleaseStepEndpoints()
            .MapStackEndpoints()
            .MapReadinessEndpoints()
            .MapVerificationEndpoints()
            .MapCaseSuggestionEndpoints()
            .MapImportEndpoints()
            .MapBoardEndpoints()
            .MapHomeEndpoints()
            .MapAnnotationEndpoints()
            .MapReportDefinitionEndpoints()
            .MapAnalyticsEndpoints()
            .MapReportEndpoints()
            .MapClientEndpoints()
            .MapProjectClientEndpoints()
            .MapTimesheetEndpoints()
            .MapTimeEntryEndpoints()
            .MapRollupEndpoints()
            .MapStaffingEndpoints()
            .MapAllocationEndpoints()
            .MapRateCardEndpoints()
            .MapBudgetEndpoints()
            .MapExpenseEndpoints()
            .MapInvoiceEndpoints()
            .MapBillingSummaryEndpoints()
            .MapClientBillingEndpoints()
            .MapContractStubs(
                await ContractDocument.LoadEmbeddedAsync(cancellationToken),
                (stub, operation) => stub.GateWhenAiIsOff(operation.Method, operation.Path));
        return app;
    }
}
