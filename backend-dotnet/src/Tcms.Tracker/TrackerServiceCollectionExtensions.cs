using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Tenancy;
using Tcms.Tracker.Agent;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Comments;
using Tcms.Tracker.DocLinks;
using Tcms.Tracker.Facts;
using Tcms.Tracker.Imports;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Pending;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Workflow;

namespace Tcms.Tracker;

public static class TrackerServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>tracker</c> module: its sixteen mappings on <c>TcmsDbContext</c>'s model, the services of issues, the
    /// workflow and their two mirrors, of boards, cards, ranks, labels, releases and verification, the mirrors' outbox handlers, and
    /// stand-ins for the import services not ported yet.
    /// </summary>
    public static IServiceCollection AddTcmsTracker(this IServiceCollection services)
    {
        services.RegisterModule(typeof(TrackerServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<IssueViews>();
        services.AddScoped<IssueService>();
        services.AddScoped<IssueWriteService>();
        services.AddScoped<IssueSearchService>();
        services.AddScoped<TrackerAudit>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        services.AddScoped<ITransitionService, TransitionService>();
        services.AddScoped<CommentService>();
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
        services.AddScoped<ILabelService, LabelService>();
        services.AddScoped<ReleaseFacts>();
        services.AddScoped<LinkedCaseFacts>();
        services.AddScoped<ProjectCardsReader>();
        services.AddScoped<IBoardCardService, BoardCardService>();
        services.AddScoped<IBoardMoveService, BoardMoveService>();
        services.AddScoped<IRankService, RankService>();
        services.AddScoped<ReadinessService>();
        services.AddScoped<IReadinessService>(provider => provider.GetRequiredService<ReadinessService>());
        services.AddScoped<RoadmapService>();
        services.AddScoped<IReleaseService, ReleaseService>();
        services.AddScoped<IVerificationService, VerificationService>();
        services.TryAddScoped<IImportReaper, PendingImportReaper>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IImportSource, PendingImportSource>());
        return services;
    }
}
