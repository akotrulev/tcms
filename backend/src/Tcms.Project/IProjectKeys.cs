namespace Tcms.Project;

/// <summary>
/// Allocates a project's issue keys — <c>ACME-1</c>, <c>OLB-42</c> — from its <c>project_key_sequence</c> row, the Java
/// <c>ProjectKeys</c>. A second allocator beside <c>Tcms.Tenancy.IDisplayKeys</c>, which numbers five entity types per
/// company; an issue key names its project, so its counter is one row per project and its prefix is <c>project.key</c>.
/// </summary>
/// <remarks>
/// Runs in the caller's company scope and joins the caller's transaction: the row lock is held until the rows that use
/// the numbers commit, and a rolled-back allocation leaves a gap rather than a reused number. A project with no counter
/// row and a project of another company (invisible under <c>FORCE ROW LEVEL SECURITY</c>) are one answer.
/// </remarks>
public interface IProjectKeys
{
    /// <summary>Reserves <paramref name="count"/> consecutive issue numbers for <paramref name="projectId"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is below one.</exception>
    /// <exception cref="InvalidOperationException">
    /// The project has no issue key counter in the active company; the message says "no issue key counter" and names
    /// <c>tcms_seed_project_defaults</c>, which creates the row and is idempotent.
    /// </exception>
    Task<ProjectKeyAllocation> AllocateAsync(Guid projectId, int count, CancellationToken cancellationToken);
}
