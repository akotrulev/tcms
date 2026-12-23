using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReleaseArea.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One area, or one part of a large area, of one cut release, with its owner (plan 041). Written by the cut; only its name and owner, and which parts exist, change afterwards.
/// </summary>
public sealed partial class ReleaseArea : ICompanyOwned
{
    private ReleaseArea()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ReleaseId { get; private set; }

    /// <summary>
    /// The Area value of the issues in it, or NULL for those with no area.
    /// </summary>
    public Guid? AreaId { get; private set; }

    /// <summary>
    /// The part within the area, from 1. Numbers are never reused by renumbering: a part that empties leaves a gap.
    /// </summary>
    public short Part { get; private set; }

    public string? Name { get; private set; }

    /// <summary>
    /// Who tests this part, or NULL. The cut carries it over from the same area and part of the stack&apos;s latest earlier release.
    /// </summary>
    public Guid? OwnerId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// When a person started testing the area or part, or NULL.
    /// </summary>
    public DateTime? TestingStartedAt { get; private set; }

    /// <summary>
    /// The tester note on this area or part&apos;s pack, or NULL.
    /// </summary>
    public string? Note { get; private set; }
}
