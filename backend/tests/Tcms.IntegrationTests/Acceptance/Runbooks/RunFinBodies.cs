using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The request bodies of a run and of the runbook and sheet it starts from, member by member as <c>docs/specs/openapi.yaml</c> names
/// them: a member that is not given is left off the wire.
/// </summary>
public static class RunFinBodies
{
    public static CaseBody Start(Guid? areaId, int part)
    {
        var body = new CaseBody()
            .With("part", part)
            .With("build", "2.4.0+318")
            .With("environment", "staging")
            .With("assistant", "Claude Code");
        return areaId is null ? body : body.With("areaId", areaId);
    }

    public static CaseBody Result(RunFinSaw saw)
    {
        ArgumentNullException.ThrowIfNull(saw);
        var body = new CaseBody().With("outcome", saw.Outcome).With("observed", saw.Observed);
        return saw.Surface is null ? body : body.With("checked", saw.Surface);
    }

    /// <summary><c>RunFinish</c>; with nothing given it is <c>{}</c>, which finishes on the results alone.</summary>
    public static CaseBody Finish(
        IReadOnlyList<CaseBody>? issues = null,
        IReadOnlyList<CaseBody>? assumptions = null,
        IReadOnlyList<CaseBody>? deviations = null,
        string? leftBehind = null)
    {
        var body = new CaseBody();
        if (issues is not null)
        {
            body.With("issues", issues);
        }

        if (assumptions is not null)
        {
            body.With("assumptions", assumptions);
        }

        if (deviations is not null)
        {
            body.With("deviations", deviations);
        }

        return leftBehind is null ? body : body.With("leftBehind", leftBehind);
    }

    public static CaseBody Issue(string key, string? result, string? note)
    {
        var body = new CaseBody().With("key", key);
        if (result is not null)
        {
            body.With("result", result);
        }

        return note is null ? body : body.With("note", note);
    }

    public static CaseBody Assumption(string? issueKey, string question, string assumed, string? answer)
    {
        var body = new CaseBody().With("question", question).With("assumed", assumed);
        if (issueKey is not null)
        {
            body.With("issueKey", issueKey);
        }

        return answer is null ? body : body.With("answer", answer);
    }

    public static CaseBody Deviation(string what, string why) => new CaseBody().With("what", what).With("why", why);

    /// <summary><c>RunAssumptionInput</c>: an empty object confirms the assumption as it stands.</summary>
    public static CaseBody Confirmation(string? correction = null) =>
        correction is null ? new CaseBody() : new CaseBody().With("correction", correction);

    /// <summary>A sheet entry whose <c>Check</c> heading holds these lines, each after <c>- </c>; none leaves the heading with no line.</summary>
    public static CaseBody Sheet(params RunFinCheck[] checks)
    {
        ArgumentNullException.ThrowIfNull(checks);
        var lines = string.Join('\n', checks.Select(check => $"- {check.Text}"));
        return new CaseBody()
            .With("body", checks.Length == 0 ? "## Check" : $"## Check\n{lines}")
            .With("questions", Array.Empty<CaseBody>())
            .With("evidenceOnly", false);
    }

    public static CaseBody RunbookTest(string title, IReadOnlyList<CaseBody> carries) =>
        new CaseBody().With("title", title).With("body", $"Arrange, do and expect: {title}.").With("carries", carries);

    public static CaseBody Carry(string issueKey, RunFinCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return new CaseBody().With("issueKey", issueKey).With("checkId", check.Id).With("checkText", check.Text);
    }

    /// <summary>The issue carried as a whole: neither a check's id nor its text.</summary>
    public static CaseBody CarryIssue(string issueKey) => new CaseBody().With("issueKey", issueKey);
}
