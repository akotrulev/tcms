using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>The <c>PUT /projects/{id}/settings</c> body the acceptance tests write, to prove who may write it.</summary>
public static class SettingsBodies
{
    public static CaseBody OnePeerReview() =>
        new CaseBody().With("requiredPeerReviews", 1).With("editAfterApproval", "RETAIN");
}
