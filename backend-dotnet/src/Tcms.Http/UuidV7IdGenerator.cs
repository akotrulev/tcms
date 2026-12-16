namespace Tcms.Http;

/// <summary>
/// UUIDv7 from the injected clock. Version 7 leads with the creation millisecond, so ids sort by when
/// they were made and B-tree inserts land at the right edge of the index.
/// </summary>
public sealed class UuidV7IdGenerator(TimeProvider time) : IIdGenerator
{
    public Guid NewId() => Guid.CreateVersion7(time.GetUtcNow());
}
