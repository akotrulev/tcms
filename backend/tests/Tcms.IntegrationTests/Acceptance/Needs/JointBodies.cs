using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>The members a joint cut adds to plan 041's cut body, written one by one.</summary>
public static class JointBodies
{
    /// <summary>A cut of the release on the path alone, with the pairs it goes without.</summary>
    public static CaseBody Cut(IReadOnlyList<string> seenKeys, params CaseBody[] acknowledged) =>
        CutBodies.Of(seenKeys, [], null, null).With("acknowledgedNeeds", acknowledged);

    /// <summary>One entry of <c>also</c>: all five members, always.</summary>
    public static CaseBody Also(
        Guid releaseId,
        IReadOnlyList<string> seenKeys,
        IReadOnlyList<string>? holdBack = null,
        string? nextVersion = null,
        string? nextTargetDate = null) =>
        CutBodies.Of(seenKeys, holdBack ?? [], nextVersion, nextTargetDate).With("releaseId", releaseId);

    public static CaseBody Pair(string key, string needsKey) => new CaseBody().With("key", key).With("needsKey", needsKey);
}
