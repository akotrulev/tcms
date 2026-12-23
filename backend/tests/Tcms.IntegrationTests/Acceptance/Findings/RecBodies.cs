using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The finding bodies member by member, with the literals of TD2's cases (<c>docs/test-cases/046-findings.md</c>, W-T1 and F2): a member a
/// test does not name is left off the wire.
/// </summary>
public static class RecBodies
{
    public const string Build = "2.4.0+318";

    public const string Environment = "stage";

    public const string Title = "Refund above the limit asks no second approver";

    public const string Steps = "1. Sign in as tester.anna and open payment PAY-881.\n2. Refund 512.00 EUR.\n3. Press Confirm.";

    public const string Expected = "A refund above 500.00 EUR asks for a second approver before it is sent.";

    public const string DecidedBy = "FI-12 acceptance criterion 1";

    public const string Actual = "The refund is sent at once; no second approver is asked.";

    public const string Account = "tester.anna, payment PAY-881";

    public const string NoFileReason = "Seen on screen.";

    /// <summary>A run of part 1 on the build and environment above; a null <paramref name="areaId"/> is "No area".</summary>
    public static CaseBody Start(Guid? areaId) =>
        RunStartBodies.Start(areaId, 1).With("build", Build).With("environment", Environment);

    /// <summary>A complete bug with a reason instead of a file; environment and build are left for the run to fill.</summary>
    public static CaseBody Bug(string title = Title) =>
        new CaseBody()
            .With("title", title)
            .With("kind", "BUG")
            .With("severity", "HIGH")
            .With("steps", Steps)
            .With("expected", Expected)
            .With("decidedBy", DecidedBy)
            .With("actual", Actual)
            .With("account", Account)
            .With("noFileReason", NoFileReason);

    /// <summary>A complete question: nothing decides what was expected.</summary>
    public static CaseBody Question(string title = "A refund of 0.00 EUR is accepted") =>
        new CaseBody()
            .With("title", title)
            .With("kind", "QUESTION")
            .With("steps", "1. Refund 0.00 EUR on PAY-881.")
            .With("actual", "The refund is accepted.")
            .With("account", Account)
            .With("noFileReason", "The API answers 200 with an empty body.");

    public static CaseBody Record(Guid runId, CaseBody report) => report.Copy().With("runId", runId);

    /// <summary>An update replaces the whole report, so the run's environment and build are sent back with it.</summary>
    public static CaseBody Update(CaseBody report, int rowVersion) =>
        report.Copy().With("environment", Environment).With("build", Build).With("rowVersion", rowVersion);

    public static CaseBody Assign(Guid? ownerId, int rowVersion) =>
        new CaseBody().With("ownerId", ownerId).With("rowVersion", rowVersion);

    public static CaseBody Note(string body, Guid? runId = null)
    {
        var note = new CaseBody().With("body", body);
        return runId is null ? note : note.With("runId", runId);
    }
}
