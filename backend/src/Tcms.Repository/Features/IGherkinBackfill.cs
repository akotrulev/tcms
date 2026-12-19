namespace Tcms.Repository.Features;

/// <summary>The migration behind <c>migrate-gherkin-source</c>, for the host that owns the verb.</summary>
public interface IGherkinBackfill
{
    /// <summary>Migrates the cases of the scope's company that are still on <c>gherkin_source</c>.</summary>
    /// <param name="actorUserId">The author of every version written.</param>
    /// <param name="dryRun">Reports what would be migrated and writes nothing.</param>
    Task<GherkinBackfillReport> RunAsync(Guid actorUserId, bool dryRun, CancellationToken cancellationToken);
}
