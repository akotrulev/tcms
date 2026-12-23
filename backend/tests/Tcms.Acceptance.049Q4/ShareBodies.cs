using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary><c>DigestInput</c> member by member.</summary>
public static class ShareBodies
{
    public static CaseBody Digest(string body, DateTimeOffset periodFrom, DateTimeOffset periodTo) =>
        new CaseBody().With("body", body).With("periodFrom", periodFrom).With("periodTo", periodTo);
}
