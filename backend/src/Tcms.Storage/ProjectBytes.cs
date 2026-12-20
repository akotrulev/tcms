namespace Tcms.Storage;

/// <summary>What one project's files weigh.</summary>
public sealed record ProjectBytes(Guid ProjectId, long Bytes);
