using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Billing;
using Tcms.Crm;
using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Pages;
using Tcms.Execution;
using Tcms.Execution.Attachments;
using Tcms.Execution.Defects;
using Tcms.Execution.Executions;
using Tcms.Execution.Ingestion;
using Tcms.Execution.Plans;
using Tcms.Execution.Runs;
using Tcms.Execution.Schedules;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Integration.Notifications;
using Tcms.Project;
using Tcms.Reporting;
using Tcms.Repository.Cases;
using Tcms.Repository.Conditions;
using Tcms.Repository.Health;
using Tcms.Repository.Proposals;
using Tcms.Repository.Suites;
using Tcms.Server.Seeding;
using Tcms.Staffing;
using Tcms.Time;
using Tcms.Tracker;
using Tcms.Tracker.Issues;
using Tcms.Tracker.PullRequests;
using SuiteView = Tcms.Http.Contract.Suite;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>
/// The content seeders over substitutes that accept every write, so a test arranges only the answer it is about. Each
/// accepted write answers with an id derived from the name it was asked under.
/// </summary>
internal sealed class ContentWorld : IAsyncDisposable
{
    private readonly ServiceProvider provider;
    private readonly AsyncServiceScope scope;

    public ContentWorld()
    {
        AcceptTheRepository();
        AcceptTheExecution();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Fixed.MidDecember);
        services.AddSingleton(Store).AddSingleton(Settings).AddSingleton(Classification).AddSingleton(Values);
        services.AddSingleton(Conditions).AddSingleton(Suites).AddSingleton(SuiteStatuses).AddSingleton(Cases);
        services.AddSingleton(CaseStatuses).AddSingleton(Reviews).AddSingleton(Proposals).AddSingleton(Configurations);
        services.AddSingleton(Plans).AddSingleton(PlanStatuses).AddSingleton(Runs).AddSingleton(RunReads);
        services.AddSingleton(RunStatuses).AddSingleton(Executions).AddSingleton(Evidence).AddSingleton(Defects);
        services.AddSingleton(Ingestion).AddSingleton(Schedules).AddSingleton(Rollups).AddSingleton(Facts).AddSingleton(Health);
        WorkspaceCollaborators(services);

        services.AddScoped<DemoProjectSeeder>().AddScoped<DemoRepositorySeeder>().AddScoped<DemoLifecycleSeeder>();
        services.AddScoped<DemoExecutionSeeder>().AddScoped<DemoPlanSeeder>().AddScoped<DemoRunSeeder>();
        services.AddScoped<DemoAutomationSeeder>().AddScoped<DemoWorkspaceSeeder>().AddScoped<DemoDocumentSeeder>();
        services.AddScoped<DemoBoardSeeder>().AddScoped<DemoStaffingSeeder>().AddScoped<DemoTimeSeeder>();
        services.AddScoped<DemoBillingSeeder>().AddScoped<DemoIntegrationSeeder>();
        provider = services.BuildServiceProvider(validateScopes: true);
        scope = provider.CreateAsyncScope();
    }

    public DemoSeedReport Report { get; } = new();

    public IDemoStore Store { get; } = Substitute.For<IDemoStore>();

    public IProjectSettingsService Settings { get; } = Substitute.For<IProjectSettingsService>();

    public IProjectClassification Classification { get; } = Substitute.For<IProjectClassification>();

    public IClassificationValueWriteService Values { get; } = Substitute.For<IClassificationValueWriteService>();

    public IConditionService Conditions { get; } = Substitute.For<IConditionService>();

    public ISuiteWriteService Suites { get; } = Substitute.For<ISuiteWriteService>();

    public ISuiteStatusService SuiteStatuses { get; } = Substitute.For<ISuiteStatusService>();

    public ICaseCreateService Cases { get; } = Substitute.For<ICaseCreateService>();

    public ICaseStatusService CaseStatuses { get; } = Substitute.For<ICaseStatusService>();

    public IReviewWriteService Reviews { get; } = Substitute.For<IReviewWriteService>();

    public IAiProposalService Proposals { get; } = Substitute.For<IAiProposalService>();

    public IConfigurationService Configurations { get; } = Substitute.For<IConfigurationService>();

    public IPlanCreateService Plans { get; } = Substitute.For<IPlanCreateService>();

    public IPlanStatusService PlanStatuses { get; } = Substitute.For<IPlanStatusService>();

    public IRunCreateService Runs { get; } = Substitute.For<IRunCreateService>();

    public IRunService RunReads { get; } = Substitute.For<IRunService>();

    public IRunStatusService RunStatuses { get; } = Substitute.For<IRunStatusService>();

    public IExecutionService Executions { get; } = Substitute.For<IExecutionService>();

    public IEvidenceService Evidence { get; } = Substitute.For<IEvidenceService>();

    public IDefectLinkService Defects { get; } = Substitute.For<IDefectLinkService>();

    public IIngestionService Ingestion { get; } = Substitute.For<IIngestionService>();

    public IRunScheduleService Schedules { get; } = Substitute.For<IRunScheduleService>();

    public IRollupRefresh Rollups { get; } = Substitute.For<IRollupRefresh>();

    public IExecutionFactRefresh Facts { get; } = Substitute.For<IExecutionFactRefresh>();

    public ICaseHealthRecompute Health { get; } = Substitute.For<ICaseHealthRecompute>();

    public T Get<T>()
        where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

    public async ValueTask DisposeAsync()
    {
        await scope.DisposeAsync();
        await provider.DisposeAsync();
    }

    public static TestCase Case(string title, string? automationKey = null) =>
        Views.Of<TestCase>(new { id = Ids.Of(title), automationKey });

    /// <summary>A run whose checklist is one execution per id.</summary>
    public void RunHolds(params Guid[] executionIds) =>
        RunReads.FindOneAsync(default, default, default, default).ReturnsForAnyArgs(Views.Of<TestRunDetail>(
            new { executions = executionIds.Select(id => new { id }) }));

    private void AcceptTheRepository()
    {
        Settings.UpdateAsync(default, default, default, default)
            .ReturnsForAnyArgs(new SettingsWrite.Updated(Views.Of<ProjectSettings>(new { })));
        Classification.VocabularyAsync(default, default)
            .ReturnsForAnyArgs([Views.Of<ClassificationDimension>(new { id = Ids.Of("feature"), key = "feature" })]);
        Values.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(call => new ClassificationWrite.Created(
            Views.Of<ClassificationValue>(new { id = Ids.Of(call.Arg<ClassificationValueBody>()?.Name ?? "") })));
        Conditions.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(call => new ConditionWrite.Created(
            Views.Of<Condition>(new { id = Ids.Of(call.Arg<ConditionBody>()?.Title ?? "") })));
        Suites.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(call => new SuiteWrite.Created(
            Views.Of<SuiteView>(new { id = Ids.Of(call.Arg<SuiteBody>()?.Name ?? "") })));
        Cases.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(call => new CaseWrite.Created(
            Case(call.Arg<CaseRequest>()?.Title ?? "", call.Arg<CaseRequest>()?.AutomationKey)));
        Proposals.FileAsync(default, default, default, default, default).ReturnsForAnyArgs(new ProposalWrite.Forbidden());
    }

    private void AcceptTheExecution()
    {
        Store.ResultStatusIdsAsync(default, default).ReturnsForAnyArgs(
            new[] { "Passed", "Failed", "Blocked", "Skipped" }.ToDictionary(name => name, Ids.Of));
        Configurations.ListAsync(default, default, default).ReturnsForAnyArgs(
            [Views.Of<Configuration>(new { id = Ids.Of("configuration"), isDefault = true })]);
        Plans.CreateAsync(default, default, default!, default, default)
            .ReturnsForAnyArgs(new PlanWrite.Created(Views.Of<TestPlan>(new { id = Ids.Of("plan") })));
        Runs.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(call => new RunWrite.Created(
            Views.Of<TestRun>(new { id = Ids.Of(call.Arg<RunWriteBody>()?.Name ?? "") })));
        RunHolds(Ids.Of("one"), Ids.Of("two"), Ids.Of("three"), Ids.Of("four"));
        Executions.FindAsync(default, default, default, default, default).ReturnsForAnyArgs(Views.Of<TestExecution>(
            new { steps = new[] { new { stepId = Ids.Of("first step") }, new { stepId = Ids.Of("last step") } } }));
        Executions.RecordAsync(default, default, default, default, default!, default, default)
            .ReturnsForAnyArgs(new ExecutionWrite.Updated(Views.Of<TestExecution>(new { })));
        Ingestion.IngestAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new IngestionWrite.Ingested(Views.Of<IngestionJob>(new { }), 1));
        Schedules.CreateAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new RunScheduleWrite.Created(Views.Of<RunSchedule>(new { })));
    }

    /// <summary>What the workspace seeder writes through, refusing everything: its own rules are its own tests.</summary>
    private static void WorkspaceCollaborators(ServiceCollection services)
    {
        var pages = Substitute.For<IDocPageWriteService>();
        var artifacts = Substitute.For<IArtifactWriteService>();
        var reportJobs = Substitute.For<IReportJobService>();
        var channels = Substitute.For<INotificationChannelService>();
        var tokens = Substitute.For<IApiTokenService>();
        var profiles = Substitute.For<IProfileService>();
        var clients = Substitute.For<IClientService>();
        pages.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new DocPageWrite.Forbidden());
        artifacts.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new ArtifactWrite.Forbidden());
        reportJobs.RequestAsync(default, default, default, default, default, default, default, default)
            .ReturnsForAnyArgs(new ReportJobRequest.Forbidden());
        channels.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(new NotificationChannelWrite.Forbidden());
        tokens.IssueAsync(default, default!, default).ReturnsForAnyArgs(new ApiTokenOutcome.Forbidden());
        profiles.ListSkillsAsync(default, default)
            .ReturnsForAnyArgs(new StaffingOutcome<IReadOnlyList<Skill>>.Written([]));
        clients.ListAsync(default, default, default, default)
            .ReturnsForAnyArgs(new CrmOutcome<IReadOnlyList<Client>>.Forbidden());

        services.AddSingleton(pages).AddSingleton(artifacts).AddSingleton(reportJobs).AddSingleton(channels).AddSingleton(tokens);
        services.AddSingleton(profiles).AddSingleton(clients);
        services.AddSingleton(Substitute.For<IReportJobRunner>()).AddSingleton(Substitute.For<IWorkflowService>());
        services.AddSingleton(Substitute.For<IIssueWriteService>()).AddSingleton(Substitute.For<ITransitionService>())
            .AddSingleton(Substitute.For<IIssueBlockService>())
            .AddSingleton(Substitute.For<IPullRequestSeed>());
        services.AddSingleton(Substitute.For<IAbsenceService>()).AddSingleton(Substitute.For<IAllocationService>());
        services.AddSingleton(Substitute.For<IProjectClientService>()).AddSingleton(Substitute.For<IIssueFactProjection>());
        services.AddSingleton(Substitute.For<ITimeEntryService>()).AddSingleton(Substitute.For<ITimesheetService>());
        services.AddSingleton(Substitute.For<IRateCardService>()).AddSingleton(Substitute.For<IBudgetService>());
        services.AddSingleton(Substitute.For<IExpenseService>()).AddSingleton(Substitute.For<IInvoiceService>());
    }
}
