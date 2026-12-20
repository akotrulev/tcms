namespace Tcms.Storage.UnitTests;

/// <summary>A disk whose numbers the test names; <paramref name="free"/> is asked at every read.</summary>
internal sealed class FakeDisk(long total, Func<long> free) : IDiskSpace
{
    public long FreeBytes => free();

    public long TotalBytes => total;
}
