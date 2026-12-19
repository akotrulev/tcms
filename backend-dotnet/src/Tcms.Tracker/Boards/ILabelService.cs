using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The Java <c>LabelService</c>: a project's labels and the set each issue carries.</summary>
public interface ILabelService
{
    /// <summary>The project's labels by name; null when the project is not reachable.</summary>
    Task<IReadOnlyList<Label>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);

    Task<TrackerGate<LabelOutcome>> CreateAsync(Guid userId, Guid projectId, LabelInput input, CancellationToken cancellationToken);

    Task<TrackerGate<LabelOutcome>> UpdateAsync(Guid userId, Guid labelId, LabelInput input, CancellationToken cancellationToken);

    Task<TrackerGate<LabelOutcome>> DeleteAsync(Guid userId, Guid labelId, CancellationToken cancellationToken);

    /// <summary>Replaces the whole set the issue carries.</summary>
    Task<TrackerGate<LabelOutcome>> PutIssueLabelsAsync(
        Guid userId, string key, IssueLabelsInput input, CancellationToken cancellationToken);
}

/// <summary>The Java <c>LabelService.Outcome</c>.</summary>
public abstract record LabelOutcome
{
    private LabelOutcome()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : LabelOutcome;

    public sealed record Duplicate(string Name) : LabelOutcome;

    public sealed record Written(Label View) : LabelOutcome;

    public sealed record Deleted : LabelOutcome;

    public sealed record Replaced(IReadOnlyList<Label> Views) : LabelOutcome;
}
