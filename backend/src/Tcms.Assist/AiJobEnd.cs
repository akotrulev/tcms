namespace Tcms.Assist;

/// <summary>A job that has just ended, with its stored status.</summary>
public sealed record AiJobEnd(Guid JobId, Guid ProjectId, string Status);
