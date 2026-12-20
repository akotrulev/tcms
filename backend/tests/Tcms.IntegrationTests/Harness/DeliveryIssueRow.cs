namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One row of the tracker's projection as the analytics tests seed it (plan 031 Q3): a counted story with its release
/// assignment, completion and status kind. <see cref="CreatedAt"/> is also when it entered its status.
/// </summary>
public sealed record DeliveryIssueRow(string Key, string Title, string StatusKind, DateTimeOffset CreatedAt)
{
    public Guid? ReleaseId { get; init; }

    public DateTimeOffset? ReleaseAssignedAt { get; init; }

    public DateTimeOffset? DoneAt { get; init; }

    /// <summary>When it was moved into the release; the burn-up's done line steps here (plan 036).</summary>
    public DateTimeOffset? ReleaseIncludedAt { get; init; }
}
