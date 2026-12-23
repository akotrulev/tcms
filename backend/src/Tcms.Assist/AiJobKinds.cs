using Tcms.Assist.Persistence;

namespace Tcms.Assist;

/// <summary>The registered <see cref="IAiJobKind"/>s, by name.</summary>
internal sealed class AiJobKinds(IEnumerable<IAiJobKind> kinds)
{
    private readonly Dictionary<string, IAiJobKind> byName = kinds.ToDictionary(kind => kind.Name, StringComparer.Ordinal);

    public string[] Names => [.. byName.Keys];

    public IAiJobKind? Find(string name) => byName.GetValueOrDefault(name);

    /// <summary>Tells the job's kind it ended. A kind no longer registered has nobody to tell.</summary>
    public Task EndedAsync(AiJob job, CancellationToken cancellationToken) =>
        Find(job.Kind) is { } kind
            ? kind.EndedAsync(EndOf(job), cancellationToken)
            : Task.CompletedTask;

    private static AiJobEnd EndOf(AiJob job) => new(job.Id, job.ProjectId, job.Status)
    {
        RequestedBy = job.RequestedBy,
        Unattended = job.Unattended,
        SubjectId = job.SubjectId,
        SubjectKey = job.SubjectKey,
        StartedAt = job.StartedAt is { } started ? new DateTimeOffset(DateTime.SpecifyKind(started, DateTimeKind.Utc)) : null,
    };
}
