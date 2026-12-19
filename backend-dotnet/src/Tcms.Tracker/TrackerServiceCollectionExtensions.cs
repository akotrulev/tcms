using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Tenancy;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Imports;
using Tcms.Tracker.Pending;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker;

public static class TrackerServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>tracker</c> module: its sixteen mappings on <c>TcmsDbContext</c>'s model, and stand-ins for the services
    /// not ported yet.
    /// </summary>
    public static IServiceCollection AddTcmsTracker(this IServiceCollection services)
    {
        services.RegisterModule(typeof(TrackerServiceCollectionExtensions).Assembly);
        services.TryAddScoped<IIssueFactProjection, PendingIssueFactProjection>();
        services.TryAddScoped<IDocLinkProjection, PendingDocLinkProjection>();
        services.TryAddScoped<IWorkflowService, PendingWorkflowService>();
        services.TryAddScoped<ITransitionService, PendingTransitionService>();
        services.TryAddScoped<IBoardConfigService, PendingBoardConfigService>();
        services.TryAddScoped<IBoardCoverageService, PendingBoardCoverageService>();
        services.TryAddScoped<ILabelService, PendingLabelService>();
        services.TryAddScoped<IBoardCardService, PendingBoardCardService>();
        services.TryAddScoped<IBoardMoveService, PendingBoardMoveService>();
        services.TryAddScoped<IRankService, PendingRankService>();
        services.TryAddScoped<IReleaseService, PendingReleaseService>();
        services.TryAddScoped<IReadinessService, PendingReadinessService>();
        services.TryAddScoped<IVerificationService, PendingVerificationService>();
        services.TryAddScoped<IImportReaper, PendingImportReaper>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IImportSource, PendingImportSource>());
        return services;
    }
}
