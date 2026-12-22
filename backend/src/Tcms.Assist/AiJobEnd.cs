namespace Tcms.Assist;

/// <summary>A job that has just ended, with its stored status.</summary>
public sealed record AiJobEnd(Guid JobId, Guid ProjectId, string Status)
{
    /// <summary>Who asked for the job, or null for the product itself.</summary>
    public Guid? RequestedBy { get; init; }

    public bool Unattended { get; init; }

    public Guid? SubjectId { get; init; }

    public string? SubjectKey { get; init; }

    /// <summary>When the last run began, or null for a job never claimed.</summary>
    public DateTimeOffset? StartedAt { get; init; }
}
