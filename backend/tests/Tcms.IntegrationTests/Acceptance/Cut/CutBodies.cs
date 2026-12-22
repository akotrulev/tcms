using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>The request bodies of this feature's tests, written member by member so that a <c>null</c> is sent as one (plan 041 D13).</summary>
public static class CutBodies
{
    /// <summary>A cut: all four members, always.</summary>
    public static CaseBody Of(
        IReadOnlyList<string> seenKeys, IReadOnlyList<string> holdBack, string? nextVersion, string? nextTargetDate) =>
        new CaseBody()
            .With("seenKeys", seenKeys)
            .With("holdBack", holdBack)
            .With("nextVersion", nextVersion)
            .With("nextTargetDate", nextTargetDate);

    /// <summary>A settings update with its two required members, leaving <c>releaseAreaLimit</c> out: the stored limit stays.</summary>
    public static CaseBody Settings() =>
        new CaseBody().With("requiredPeerReviews", 0).With("editAfterApproval", "RETAIN");

    /// <summary>A settings update that states the limit; <c>null</c> turns splitting off.</summary>
    public static CaseBody SettingsWithLimit(int? limit) => Settings().With("releaseAreaLimit", limit);
}
