using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Stack.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// A named part of a project that ships on its own cadence — Backend, Frontend, Mobile (plan 036). A project&apos;s releases belong to a stack, an issue carries at most one, and a repository may name one. Name 1 to 40 characters, unique per project in any case. Not a feature area: that is the classification dimension, and a stack is what gets versioned and released.
/// </summary>
public sealed partial class Stack : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Stack()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// Order in the project, from 0. Rewritten as a whole by the reorder operation, so it is never unique: two rows may tie mid-write and name breaks the tie, issue.rank&apos;s reasoning.
    /// </summary>
    public int Position { get; private set; }

    /// <summary>
    /// NULL while the stack is active. An archived stack has no open release, cannot be set on an issue and is kept because issues and releases of it still exist; unarchiving opens a release again.
    /// </summary>
    public DateTime? ArchivedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// What the stack&apos;s pack prompts tell a tester&apos;s assistant to do; NULL means the built-in procedure.
    /// </summary>
    public string? TestProcedure { get; private set; }
}
