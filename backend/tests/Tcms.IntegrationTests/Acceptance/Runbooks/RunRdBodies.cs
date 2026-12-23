using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The request bodies of a run and of the runbook and sheet it starts from, member by member as <c>docs/specs/openapi.yaml</c> names
/// them: a member that is not given is left off the wire.
/// </summary>
public static class RunRdBodies
{
    /// <summary>TD2's marker: it stands in the runbook's notes and in every test body, and in no prompt.</summary>
    public const string BookMarker = "BOOK-MARKER-77";

    public static CaseBody Start(Guid areaId, int part) =>
        new CaseBody()
            .With("areaId", areaId)
            .With("part", part)
            .With("build", "2.4.0+318")
            .With("environment", "staging")
            .With("assistant", "Claude Code");

    public static CaseBody Result(RunRdSaw saw, IReadOnlyList<Guid> draftIds)
    {
        ArgumentNullException.ThrowIfNull(saw);
        ArgumentNullException.ThrowIfNull(draftIds);
        var body = new CaseBody().With("outcome", saw.Outcome).With("observed", saw.Observed);
        if (saw.Surface is not null)
        {
            body.With("checked", saw.Surface);
        }

        return draftIds.Count == 0 ? body : body.With("draftIds", draftIds);
    }

    /// <summary>TD2's <c>FIN</c> of <c>W-RUN1</c>: DPT-4's evidence, two assumptions, one deviation and what was left behind.</summary>
    public static CaseBody ReferenceFinish(string refund, string cache) =>
        new CaseBody()
            .With(
                "issues",
                new[] { new CaseBody().With("key", cache).With("result", "PASS").With("note", "CI run 4812 on main passed") })
            .With(
                "assumptions",
                new[]
                {
                    new CaseBody()
                        .With("issueKey", refund)
                        .With("question", "Is a refund of exactly 500.00 EUR approved by one person?")
                        .With("assumed", "Yes, one approver is enough.")
                        .With("answer", "Yes"),
                    new CaseBody().With("question", "Which browser is used?").With("assumed", "Chrome"),
                })
            .With("deviations", new[] { new CaseBody().With("what", "T4 not run").With("why", "no declined card") })
            .With("leftBehind", "Two test refunds in the sandbox shop");

    public static CaseBody Notes() => new CaseBody().With("body", $"Sign in as the sandbox shop's staff. {BookMarker}");

    public static CaseBody RunbookTest(string title, IReadOnlyList<CaseBody> carries) =>
        new CaseBody().With("title", title).With("body", $"Arrange, do and expect: {title}. {BookMarker}").With("carries", carries);

    public static CaseBody Carry(string issueKey, RunRdCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return new CaseBody().With("issueKey", issueKey).With("checkId", check.Id).With("checkText", check.Text);
    }

    /// <summary>The issue carried as a whole: neither a check's id nor its text.</summary>
    public static CaseBody CarryIssue(string issueKey) => new CaseBody().With("issueKey", issueKey);

    /// <summary>A sheet entry whose <c>Check</c> heading holds these lines as written; none leaves the heading with no line.</summary>
    public static CaseBody Sheet(params string[] lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return new CaseBody()
            .With("body", string.Join('\n', lines.Prepend("## Check")))
            .With("questions", Array.Empty<CaseBody>())
            .With("evidenceOnly", false);
    }

    /// <summary><see cref="Sheet"/> with each check on a line of its own after <c>- </c>.</summary>
    public static CaseBody Checks(params RunRdCheck[] checks)
    {
        ArgumentNullException.ThrowIfNull(checks);
        return Sheet(checks.Select(check => $"- {check.Text}").ToArray());
    }
}
