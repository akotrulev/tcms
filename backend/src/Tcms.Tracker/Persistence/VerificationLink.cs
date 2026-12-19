using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in VerificationLink.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// The retired work-item link table&apos;s successor, and the same shape for the same reason: a polymorphic reference across a module boundary, WITH NO FOREIGN KEY on target_id. Scope §3 — nearly everything in a PM system points at an issue, and tracker is not a foundation module, so the pointer is an id and the price is integrity enforced in application code. TEST_CASE is the target type story H7 needs and it costs one enum member; the rows arrive with M3. The predecessor was dropped in V4 after V3 copied its rows here.
/// </summary>
public sealed partial class VerificationLink : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private VerificationLink()
    {
    }
#pragma warning restore CS8618

    public Guid CompanyId { get; private set; }

    public Guid IssueId { get; private set; }

    public string TargetType { get; private set; }

    public Guid TargetId { get; private set; }
}
