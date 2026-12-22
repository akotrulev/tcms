using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>The request bodies, written member by member so that a <c>null</c> is sent as one (plan 041 D13).</summary>
public static class AreaBodies
{
    /// <summary>A cut of <paramref name="seenKeys"/>: nothing held back, the proposed version, no date.</summary>
    public static CaseBody Cut(IReadOnlyList<string> seenKeys) =>
        new CaseBody()
            .With("seenKeys", seenKeys)
            .With("holdBack", Array.Empty<string>())
            .With("nextVersion", null)
            .With("nextTargetDate", null);

    /// <summary>One release area with its owner and name as they should now be; a null <paramref name="areaId"/> is "No area".</summary>
    public static CaseBody Area(Guid? areaId, int part, Guid? ownerId, string? name) =>
        new CaseBody()
            .With("areaId", areaId)
            .With("part", part)
            .With("ownerId", ownerId)
            .With("name", name);

    public static CaseBody Part(int part) => new CaseBody().With("part", part);
}
