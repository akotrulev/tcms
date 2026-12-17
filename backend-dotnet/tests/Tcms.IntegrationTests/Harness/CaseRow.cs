namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A <c>test_case</c> row as the case read tests seed it (plan 027 Q2): the display key and its sequence number, the title and
/// every authored column the Java fixtures wrote by SQL. A member left at its default is the Java fixture's default; a suite id
/// of null files the case in no suite.
/// </summary>
public sealed record CaseRow(string Key, long KeySeq, string Title)
{
    public Guid? SuiteId { get; init; }

    public string? Description { get; init; }

    public string? Objective { get; init; }

    public string? ExpectedOutcome { get; init; }

    public string StepFormat { get; init; } = "STRUCTURED";

    public string? GherkinSource { get; init; }

    public string Priority { get; init; } = "MEDIUM";

    public string? Severity { get; init; }

    public int? EstimatedDurationSec { get; init; }

    public string Lifecycle { get; init; } = "DRAFT";

    public string Automation { get; init; } = "MANUAL";

    public string? AutomationKey { get; init; }

    /// <summary>What <c>ck_not_automatable_reason</c> demands of a <c>NOT_AUTOMATABLE</c> row; unused for any other status.</summary>
    public string NotAutomatableReason { get; init; } = "Third-party captcha";

    public Guid? OwnerId { get; init; }

    public Guid? CreatedBy { get; init; }

    public int CurrentVersionNo { get; init; } = 1;

    public long LockVersion { get; init; }

    public bool Deleted { get; init; }
}
