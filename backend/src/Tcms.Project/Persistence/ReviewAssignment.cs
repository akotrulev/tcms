using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReviewAssignment.Behaviour.cs.
namespace Tcms.Project.Persistence;

/// <summary>
/// Who was ASKED to review (V25, plan §6g). A worklist entry, not part of the audit record — that is review_participation. Unassigning deletes the row, and a deleted team takes its requests with it.
/// </summary>
public sealed partial class ReviewAssignment : ICompanyOwned
{
    private ReviewAssignment()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ReviewId { get; private set; }

    /// <summary>
    /// One named person. Mutually exclusive with assignee_team_id — see ck_review_assignment_one_assignee. References instance-level app_user, so the FK alone does NOT prove the person belongs to this company: ReviewAssignmentService checks project visibility, which is the §71 defect one table over.
    /// </summary>
    public Guid? AssigneeUserId { get; private set; }

    /// <summary>
    /// A team, any member of which may action it (§6g). ON DELETE CASCADE, unlike role_assignment&apos;s identically-shaped column, because what is lost is a request rather than a grant — see this migration&apos;s header for why §71&apos;s 409 is deliberately not extended here.
    /// </summary>
    public Guid? AssigneeTeamId { get; private set; }

    public DateTime AssignedAt { get; private set; }

    /// <summary>
    /// Who asked. Nullable like every other actor column in this schema (§66): an offboarded account does not un-ask the question.
    /// </summary>
    public Guid? AssignedBy { get; private set; }
}
