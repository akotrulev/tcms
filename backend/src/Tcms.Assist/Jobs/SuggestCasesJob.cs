using System.Text.Json.Nodes;

namespace Tcms.Assist.Jobs;

/// <summary>
/// Suggesting test cases for one issue (plan 047): what a run is queued as and what it is told. The run files suggestions and
/// proposals through its tools, so its end raises nothing.
/// </summary>
internal sealed class SuggestCasesJob : IAiJobKind
{
    public const string KindName = "case.suggest";

    private const string InstructionsResource = "Tcms.Assist.Jobs.SuggestCases.md";
    private const string IssueInput = "issueKey";

    public string Name => KindName;

    public string Title => "Suggest test cases for an issue";

    public IReadOnlyList<string> Tools { get; } =
        ["tcms_read_case_suggestions", "tcms_write_case_suggestions", "tcms_search_cases", "tcms_open_case"];

    /// <summary>One open job per issue, which is its subject. The person who asked runs it: the server agent does not.</summary>
    public static AiJobRequest RequestOf(CaseSuggestionIssue issue, Guid requestedBy)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var input = new JsonObject { [IssueInput] = issue.Key };
        return new AiJobRequest(
            issue.ProjectId, KindName, requestedBy, Unattended: false, $"{KindName}:{issue.Id:D}", input)
        {
            SubjectId = issue.Id,
            SubjectKey = issue.Key,
        };
    }

    /// <summary>The standing instructions, then which issue this run is about. Nothing a person wrote on it is added.</summary>
    public string Instructions(AiJobSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        using var stream = typeof(SuggestCasesJob).Assembly.GetManifestResourceStream(InstructionsResource)
                           ?? throw new InvalidOperationException($"{InstructionsResource} is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        return $"""
            {reader.ReadToEnd().TrimEnd()}

            ## This run

            - `issue`: `{subject.Input.GetProperty(IssueInput).GetString()}`
            """;
    }

    public Task EndedAsync(AiJobEnd end, CancellationToken cancellationToken) => Task.CompletedTask;
}
