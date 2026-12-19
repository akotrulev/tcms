namespace Tcms.Server.Seeding;

/// <summary>Fills one project's content (the Java <c>DemoProjectSeeder.seed</c>). Plan 033 B3 implements it.</summary>
/// <remarks>The caller's scope is entered in the company; the seeder writes through module services only.</remarks>
public interface IDemoProjectSeeder
{
    /// <param name="cast">The people who may author in this project.</param>
    /// <param name="spec">The project, and how much content it gets.</param>
    /// <param name="projectId">The project, which exists and is not archived yet on a first run.</param>
    /// <param name="force">Add content to a project that already holds cases.</param>
    Task SeedAsync(
        DemoCast cast,
        DemoSeedPlan.ProjectSpec spec,
        Guid projectId,
        bool force,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken);
}
