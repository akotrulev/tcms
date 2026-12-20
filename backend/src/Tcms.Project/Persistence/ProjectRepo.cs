using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ProjectRepo.Behaviour.cs.
namespace Tcms.Project.Persistence;

/// <summary>
/// Reference data (D16): the repositories a project spans and how each is built. This product never holds, clones or builds a repository — this is what a new joiner or an assistant is told to check out. A project with none is normal, so tcms_seed_project_defaults seeds none. THERE IS NO LOCAL PATH COLUMN: the checkout path is machine-specific and lives in the developer&apos;s MCP config, not here (D25). THERE IS NO CREDENTIAL COLUMN: this product opens no PR and clones nothing.
/// </summary>
public sealed partial class ProjectRepo : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ProjectRepo()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    public string Url { get; private set; }

    public string DefaultBranch { get; private set; }

    public string Subdirectory { get; private set; }

    /// <summary>
    /// The verify command for THIS repository (D16). One command per repository, never one per project: TCMS is itself three stacks with three gates and no root build, and a single wrapper would say &quot;the build broke&quot; rather than which stack.
    /// </summary>
    public string BuildCommand { get; private set; }

    /// <summary>
    /// Order within the project, from 0. The lowest-position row renders as &quot;primary&quot; (settings-repositories.html); primary is computed, not stored — a second boolean would be a second source of truth for the same fact.
    /// </summary>
    public int Position { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    /// <summary>
    /// The stack this repository builds, or NULL. Informational: it tells a developer or an assistant which stack&apos;s release a change in this repository belongs to.
    /// </summary>
    public Guid? StackId { get; private set; }
}
