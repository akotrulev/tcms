using Tcms.Http;

namespace Tcms.Project.UnitTests;

/// <summary>Distinct ids for test rows, from the generator the host uses (<c>Guid.NewGuid</c> is banned).</summary>
internal static class TestIds
{
    private static readonly UuidV7IdGenerator Generator = new(TimeProvider.System);

    public static Guid Next() => Generator.NewId();
}
