namespace Tcms.IntegrationTests.Harness;

/// <summary><c>ProjectSettingsUpdate</c> as the Java <c>TrackTimeSettingTest</c> sent it (plan 032 Q1).</summary>
public static class TrackTimeBodies
{
    /// <summary>The whole document, with review off and <paramref name="trackTime"/> said.</summary>
    public static CaseBody Full(bool trackTime) =>
        new CaseBody()
            .With("reviewEnabledCase", false)
            .With("reviewEnabledSuite", false)
            .With("reviewEnabledPlan", false)
            .With("reviewEnabledDoc", false)
            .With("requiredPeerReviews", 0)
            .With("authorMayApproveOwnWork", false)
            .With("editAfterApproval", "RETAIN")
            .With("requireApprovedCaseForRun", false)
            .With("reviewEnabledIssue", false)
            .With("trackTime", trackTime);

    /// <summary>What the Review screen saves: a peer count and the one other required member, <c>trackTime</c> left out.</summary>
    public static CaseBody WithoutTrackTime() =>
        new CaseBody().With("requiredPeerReviews", 2).With("editAfterApproval", "RETAIN");
}
