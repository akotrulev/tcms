namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The ids of one <see cref="WorkBoardSeeder"/> seed. <c>Project</c> is <c>BRDA</c>, <c>SecondProject</c> <c>BRDC</c> (the lead
/// is granted on both) and <c>OtherProject</c> <c>BRDB</c> (only the teammate is); <c>UmbraProject</c> is another company's.
/// </summary>
public sealed record WorkBoardWorld
{
    public required Guid CompanyId { get; init; }

    public required Guid Project { get; init; }

    public required Guid OtherProject { get; init; }

    public required Guid SecondProject { get; init; }

    public required Guid UmbraProject { get; init; }

    /// <summary>Test Lead on <c>Project</c> and <c>SecondProject</c>.</summary>
    public required Guid Lead { get; init; }

    public required Guid Viewer { get; init; }

    /// <summary>An active member holding nothing.</summary>
    public required Guid NoGrant { get; init; }

    /// <summary>On the delivery team with the lead, and granted on <c>OtherProject</c>, which the lead is not.</summary>
    public required Guid Teammate { get; init; }

    /// <summary>A Viewer on <c>Project</c> and on no team.</summary>
    public required Guid Outsider { get; init; }

    public required Guid Suite { get; init; }

    /// <summary><c>TC-4</c>: flagged in <c>case_health</c> and quarantined.</summary>
    public required Guid Flagged { get; init; }

    /// <summary><c>TC-12</c>: owned by the viewer, quarantined by the lead.</summary>
    public required Guid Quarantined { get; init; }

    /// <summary><c>TC-5</c>: under review, asked of the lead.</summary>
    public required Guid UnderReview { get; init; }

    public required Guid OpenReview { get; init; }

    /// <summary>Lead, viewer and teammate.</summary>
    public required Guid DeliveryTeam { get; init; }

    /// <summary>One member, who can see nothing.</summary>
    public required Guid QuietTeam { get; init; }

    public required Guid EmptyTeam { get; init; }

    /// <summary>Another company's team, with the lead in it.</summary>
    public required Guid UmbraTeam { get; init; }
}
