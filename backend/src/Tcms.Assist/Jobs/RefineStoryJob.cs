using System.Text.Json.Nodes;

namespace Tcms.Assist.Jobs;

/// <summary>
/// Proposing what a rough epic or story is missing (plan 048): what a run is queued as and what it is told. A run files
/// through the Tracker's refinement operations, so nothing is left to do when it ends.
/// </summary>
internal sealed class RefineStoryJob : IAiJobKind
{
    public const string KindName = "story.refine";

    private const string InstructionsResource = "Tcms.Assist.Jobs.RefineStory.md";

    public string Name => KindName;

    public string Title => "Propose criteria and tasks";

    public IReadOnlyList<string> Tools { get; } = ["tcms_read_refinement", "tcms_write_refinement", "tcms_open_doc_page"];

    /// <summary>
    /// One open job per issue, which is its subject; run on the asker's own key. The web app finds an issue's jobs by
    /// <paramref name="issueKey"/>. No issue text goes in: the run reads it through its tool.
    /// </summary>
    public static AiJobRequest RequestOf(Guid projectId, Guid issueId, string issueKey, Guid askedBy, string? note)
    {
        ArgumentException.ThrowIfNullOrEmpty(issueKey);
        var input = new JsonObject { ["issueKey"] = issueKey };
        if (note is not null)
        {
            input["note"] = note;
        }

        return new AiJobRequest(projectId, KindName, askedBy, Unattended: false, $"{KindName}:{issueId:D}", input)
        {
            SubjectId = issueId,
            SubjectKey = issueKey,
        };
    }

    /// <summary>The same text for every run: the issue and the asker's note travel in the job's input.</summary>
    public string Instructions(AiJobSubject subject)
    {
        using var stream = typeof(RefineStoryJob).Assembly.GetManifestResourceStream(InstructionsResource)
                           ?? throw new InvalidOperationException($"{InstructionsResource} is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>What a run filed stays, however it ended.</summary>
    public Task EndedAsync(AiJobEnd end, CancellationToken cancellationToken) => Task.CompletedTask;
}
