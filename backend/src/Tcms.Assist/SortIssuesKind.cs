using Tcms.Assist.Persistence;
using Tcms.Tenancy;

namespace Tcms.Assist;

/// <summary>Sorting new and changed issues (plan 040): what a run is told, and the signal that a finished one raises.</summary>
internal sealed class SortIssuesKind(IOutbox outbox) : IAiJobKind
{
    public const string KindName = "issues.sort";

    /// <summary>One open sorting job per project.</summary>
    public const string DedupeKey = "sort";

    private const string InstructionsResource = "Tcms.Assist.Jobs.SortIssues.md";

    public string Name => KindName;

    public string Title => "Sort new and changed issues";

    public IReadOnlyList<string> Tools { get; } = ["tcms_write_sorting"];

    public string Instructions(AiJobSubject subject)
    {
        using var stream = typeof(SortIssuesKind).Assembly.GetManifestResourceStream(InstructionsResource)
                           ?? throw new InvalidOperationException($"{InstructionsResource} is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>A failed or cancelled run raises nothing: its issues wait until a change asks again.</summary>
    public Task EndedAsync(AiJobEnd end, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(end);
        if (end.Status == AiJobStatus.Done)
        {
            outbox.Record(SortingSignal.Aggregate, end.ProjectId, OutboxEvents.IssuesSorted, new SortingSignal(end.ProjectId));
        }

        return Task.CompletedTask;
    }
}
