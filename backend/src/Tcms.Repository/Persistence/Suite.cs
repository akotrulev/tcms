using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Suite.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// A named collection of test cases. FLAT since V33 (§98): membership is three arms — filed (test_case.suite_id), added (suite_case), tagged (suite_tag_rule) — unioned and deduped. There is no parent and no path; execution_fact.suite_path is frozen history and describes the tree that existed when a case ran.
/// </summary>
public sealed partial class Suite : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Suite()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Key { get; private set; }

    public long KeySeq { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public int Position { get; private set; }

    public string LifecycleStatus { get; private set; }

    public int CurrentVersionNo { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The Idempotency-Key the create request carried, so a retry returns THIS suite instead of creating a second one. Opaque, client-supplied, write-once, and never read as data. NULL for every suite created before V42 and for any caller that sends no key.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }
}
