using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Review.Behaviour.cs.
namespace Tcms.Project.Persistence;

public sealed partial class Review : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Review()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// Which artifact is under review. DOC since V71 (a documentation page); the other three since V1. Paired with subject_id, which has no foreign key because the four tables are in three modules.
    /// </summary>
    public string SubjectType { get; private set; }

    public Guid SubjectId { get; private set; }

    /// <summary>
    /// An approval applies to a SPECIFIC version, including its snapshotted conditions (plan §6g).
    /// </summary>
    public int SubjectVersionNo { get; private set; }

    /// <summary>
    /// IN_REVIEW while open. Three ways to end (V22): APPROVED by someone holding *:approve, REJECTED when another person sends it back, WITHDRAWN when the submitter takes it back. The last is not a rejection and must not read as one in an audit.
    /// </summary>
    public string State { get; private set; }

    public int RequiredPeerReviews { get; private set; }

    public Guid? ApprovedBy { get; private set; }

    public DateTime? ApprovedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
