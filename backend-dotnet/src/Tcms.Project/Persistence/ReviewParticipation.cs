using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReviewParticipation.Behaviour.cs.
namespace Tcms.Project.Persistence;

public sealed partial class ReviewParticipation : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReviewParticipation()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ReviewId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>
    /// Separates a Test Engineer advisory review from a Test Lead binding approval. Only APPROVAL rows may transition review.state, and creating one requires the *:approve permission (plan §6b).
    /// </summary>
    public string Kind { get; private set; }

    public string Verdict { get; private set; }

    public string? Comment { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
