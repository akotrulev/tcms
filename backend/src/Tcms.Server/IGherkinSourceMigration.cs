namespace Tcms.Server;

/// <summary>
/// The <c>resolve</c> half of <c>migrate-gherkin-source</c> (the Java <c>MigrateGherkinSourceCommand</c>): what <c>--slug</c> and
/// <c>--actor</c> name, and nothing else. It writes nothing, whichever way it answers. The migration itself is
/// <c>GherkinBackfill</c>.
/// </summary>
public interface IGherkinSourceMigration
{
    Task<GherkinSourceResolution> ResolveAsync(string slug, string actorEmail, CancellationToken cancellationToken);
}
