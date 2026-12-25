using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tracker.Agent;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Comments;
using Tcms.Tracker.DocLinks;
using Tcms.Tracker.Facts;
using Tcms.Tracker.Imports;
using Tcms.Tracker.Issues;
using Tcms.Tracker.PullRequests;
using Tcms.Tracker.Refinement;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Cases;
using Tcms.Tracker.Releases.Changes;
using Tcms.Tracker.Releases.Findings;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.Releases.Proof;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;
using Tcms.Tracker.Sorting;
using Tcms.Tracker.Workflow;

namespace Tcms.Tracker;

public static class TrackerServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>tracker</c> module: its sixteen mappings on <c>TcmsDbContext</c>'s model, the services of issues, the
    /// workflow and their two mirrors, of the files on issues and comments with their one-time upload links and the sweeper of unclaimed ones, of boards, cards, ranks, labels, releases and verification, the mirrors' outbox handlers,
    /// and the imports: their sources, preview, runs, the runner that writes them and the job that fails stranded ones.
    /// </summary>
    public static IServiceCollection AddTcmsTracker(this IServiceCollection services)
    {
        services.RegisterModule(typeof(TrackerServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<IssueNeedReader>();
        services.AddScoped<IssueNeedService>();
        services.AddScoped<IssueViews>();
        services.AddScoped<IssueService>();
        services.AddScoped<IssueWriteService>();
        services.AddScoped<IIssueWriteService>(provider => provider.GetRequiredService<IssueWriteService>());
        services.AddScoped<IssueSearchService>();
        services.AddScoped<SortingService>();
        services.AddScoped<AreaProposalService>();
        services.AddScoped<TrackerAudit>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<TransitionService>();
        services.AddScoped<ITransitionService>(provider => provider.GetRequiredService<TransitionService>());
        services.AddScoped<IssueBlockService>();
        services.AddScoped<IIssueBlockService>(provider => provider.GetRequiredService<IssueBlockService>());
        services.AddScoped<CommentService>();
        services.AddFiles();
        services.AddScoped<WatcherService>();
        services.AddScoped<DocLinkService>();
        services.AddScoped<AgentContextService>();
        services.AddScoped<IIssueFactProjection, IssueFactProjection>();
        services.AddScoped<IDocLinkProjection, DocLinkProjection>();
        services.AddOutboxHandler<StateChanged, IssueFactOnIssuesChanged>(OutboxEvents.IssuesChanged);
        services.AddOutboxHandler<StateChanged, DocLinkRefreshOnLinksChanged>(OutboxEvents.DocLinksChanged);
        services.AddScoped<BoardConfigService>();
        services.AddScoped<IBoardConfigService>(provider => provider.GetRequiredService<BoardConfigService>());
        services.AddScoped<IBoardCoverageService, BoardCoverageService>();
        services.AddScoped<LabelService>();
        services.AddScoped<ILabelService>(provider => provider.GetRequiredService<LabelService>());
        services.AddScoped<ReleaseFacts>();
        services.AddScoped<LinkedCaseFacts>();
        services.AddScoped<ProjectCardsReader>();
        services.AddScoped<IBoardCardService, BoardCardService>();
        services.AddScoped<IBoardMoveService, BoardMoveService>();
        services.AddScoped<IRankService, RankService>();
        services.AddScoped<ReadinessService>();
        services.AddScoped<IReadinessService>(provider => provider.GetRequiredService<ReadinessService>());
        services.AddScoped<RoadmapService>();
        services.AddScoped<StackService>();
        services.AddScoped<IProjectStacks>(provider => provider.GetRequiredService<StackService>());
        services.AddScoped<ReleaseProofService>();
        services.AddScoped<IReleaseProofs, ReleaseProofs>();
        services.AddScoped<ReleaseChangesService>();
        services.AddOutboxHandler<StackChanged, StackChangedNotice>(StackChanged.EventType);
        services.AddOutboxHandler<PullRequestChanged, PullRequestHandler>(OutboxEvents.PullRequestChanged);
        services.AddOutboxHandler<SortingSignal, SortingContinuation>(OutboxEvents.IssuesSorted);
        services.AddScoped<IPullRequestSeed, PullRequestSeed>();
        services.AddScoped<ReleaseService>();
        services.AddScoped<IReleaseService>(provider => provider.GetRequiredService<ReleaseService>());
        services.AddScoped<ReleaseCaseReader>();
        services.AddScoped<ReleaseCaseService>();
        services.AddScoped<ReleaseContentsReader>();
        services.AddScoped<ReleaseCutService>();
        services.AddScoped<ReleaseAreaService>();
        services.AddScoped<TestVerdictService>();
        services.AddScoped<ReleaseStepGate>();
        services.AddScoped<ReleaseStepService>();
        services.AddScoped<SmokeTestService>();
        services.AddScoped<RunbookReader>();
        services.AddScoped<RunbookService>();
        services.AddScoped<RunReader>();
        services.AddScoped<RunService>();
        services.AddScoped<RunFinishService>();
        services.AddScoped<FindingReader>();
        services.AddScoped<FindingService>();
        services.AddScoped<FindingLogService>();
        services.AddScoped<SimilarReader>();
        services.AddScoped<PackMaterialReader>();
        services.AddScoped<PackReader>();
        services.AddScoped<PackWriteRequests>();
        services.AddScoped<PackService>();
        services.AddOutboxHandler<PackJobFinished, PackWriteContinuation>(OutboxEvents.PackJobFinished);
        services.AddScoped<IssueCaseLinks>();
        services.AddOutboxHandler<ProposedCaseAccepted, LinkProposedCaseHandler>(OutboxEvents.ProposalAccepted);
        services.AddScoped<IVerificationService, VerificationService>();
        services.AddScoped<SuggestionMaterialReader>();
        services.AddScoped<CaseSuggestionService>();
        services.AddScoped<RefinementViews>();
        services.AddScoped<RefinementMaterialReader>();
        services.AddScoped<RefinementService>();
        services.AddScoped<RefinementAcceptService>();
        services.AddImports();
        services.AddImportRuns();
        return services;
    }

    private static void AddFiles(this IServiceCollection services)
    {
        services.AddScoped<IssueFiles>();
        services.AddScoped<CheckFiles>();
        services.AddScoped<ReleaseCheckViews>();
        services.AddScoped<IssueAttachmentService>();
        services.AddScoped<UploadLinkService>();
        services.AddScoped<RunFiles>();
        services.AddScoped<FindingFiles>();
        services.AddSingleton<UploadLinkRedeemer>();
        services.AddSingleton<IDraftSweepPass, DraftSweepPass>();
        services.AddHostedService<DraftSweeper>();
    }

    /// <summary>The dispatch is an in-memory channel and nothing durable: it carries the source's credential.</summary>
    private static void AddImportRuns(this IServiceCollection services)
    {
        services.AddSingleton(Channel.CreateUnbounded<ImportDispatch>(new UnboundedChannelOptions { SingleReader = true }));
        services.AddScoped<ImportRunService>();
        services.AddScoped<ImportWriter>();
        services.AddHostedService<ImportRunner>();
        services.AddScoped<IImportReaper, ImportReaper>();
        services.AddSingleton<IImportReapPass, ImportReapPass>();
        services.AddHostedService<ImportReaperJob>();
    }

    /// <summary>
    /// The import sources behind their one named client, which logs no request: the default logger writes the URL, and the URL
    /// names the customer's site and project.
    /// </summary>
    private static void AddImports(this IServiceCollection services)
    {
        services.AddOptions<ImportSettings>().BindConfiguration(ImportSettings.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<ImportSettings>, ImportSettingsValidator>();
        services.AddHttpClient(ImportHttp.ClientName, static (provider, client) =>
            {
                client.Timeout = provider.GetRequiredService<IOptions<ImportSettings>>().Value.ReadTimeout;
                client.MaxResponseContentBufferSize = ImportHttp.MaxResponseBytes;
            })
            .ConfigurePrimaryHttpMessageHandler(ImportHttp.Handler)
            .RemoveAllLoggers();
        services.AddSingleton<ImportUrlGuard>();
        services.AddSingleton<ImportHttp>();
        services.AddSingleton<ImportSources>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IImportSource, JiraImportSource>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IImportSource, AzureDevOpsImportSource>());
        services.AddScoped<ImportPreviewService>();
    }
}
