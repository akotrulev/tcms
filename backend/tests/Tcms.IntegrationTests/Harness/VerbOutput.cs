using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads what an operator verb printed, in the Java commands' own words (<c>ProvisionCompanyCommand</c>,
/// <c>IssueInvitationCommand</c>, <c>GrantInstanceAdminCommand</c>): <c>Company id: …</c> lines, the per-part
/// <c>created</c> / <c>existed</c> report, the baseline repair count and the activation link. The Java tests read the
/// service's result record; through the verb, its stdout is the result.
/// </summary>
public sealed partial class VerbOutput(VerbRun run)
{
    public VerbRun Run { get; } = run ?? throw new ArgumentNullException(nameof(run));

    public Guid CompanyId => IdAfter("Company id: ");

    public Guid AdminUserId => IdAfter("Admin user id: ");

    public Guid UserId => IdAfter("User id: ");

    /// <summary>The first project's id; null when the run printed none.</summary>
    public Guid? ProjectId => Lines().FirstOrDefault(line => line.StartsWith("Project id: ", StringComparison.Ordinal)) is { } line
        ? Guid.Parse(line["Project id: ".Length..], CultureInfo.InvariantCulture)
        : null;

    /// <summary><c>created</c> or <c>existed</c> for a reported part (<c>company</c>, <c>first project</c>, …); <c>absent</c> when not reported.</summary>
    public string PartOutcome(string part) =>
        Lines().FirstOrDefault(line => line == $"  created {part}") is not null ? "created"
        : Lines().FirstOrDefault(line => line == $"  existed {part}") is not null ? "existed"
        : "absent";

    /// <summary>How many members this run gave the <c>company:read</c> baseline; 0 when the line is absent.</summary>
    public int BaselineGrantsCreated => BaselineLine().Match(Run.Stdout) is { Success: true } match
        ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
        : 0;

    /// <summary>The Java's <c>wasNoOp</c>, as it reaches the operator.</summary>
    public bool WasNoOp => Run.Stdout.Contains(
        "Nothing was created — this company was already provisioned.", StringComparison.Ordinal);

    /// <summary>The printed activation link; null when this run minted none.</summary>
    public string? InvitationLink => Lines()
        .Select(line => line.Trim())
        .FirstOrDefault(line => line.Contains("/accept-invitation?token=", StringComparison.Ordinal));

    /// <summary>The secret in the printed link, the way an invitee's browser reads it.</summary>
    public string InvitationSecret
    {
        get
        {
            var link = InvitationLink ?? throw new AssertionException($"this run printed no invitation link:{Environment.NewLine}{Run}");
            return Uri.UnescapeDataString(link[(link.IndexOf("?token=", StringComparison.Ordinal) + "?token=".Length)..]);
        }
    }

    private IEnumerable<string> Lines() => Run.Stdout.Split('\n').Select(line => line.TrimEnd('\r'));

    private Guid IdAfter(string label) =>
        Lines().FirstOrDefault(line => line.StartsWith(label, StringComparison.Ordinal)) is { } line
            ? Guid.Parse(line[label.Length..], CultureInfo.InvariantCulture)
            : throw new AssertionException($"no '{label.Trim()}' line:{Environment.NewLine}{Run}");

    [GeneratedRegex(@"granted the company:read baseline to (\d+) member\(s\)")]
    private static partial Regex BaselineLine();
}
