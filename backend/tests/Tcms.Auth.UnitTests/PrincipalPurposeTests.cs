using Tcms.Identity;
using Tcms.Identity.Persistence;

namespace Tcms.Auth.UnitTests;

/// <summary>Plan 045: the request says what its token is for, so a run is refused to the in-app and server assistants.</summary>
[TestFixture]
public sealed class PrincipalPurposeTests
{
    private static readonly Guid Row = Guid.Parse("e4500000-0000-4000-8000-0000000000d0");
    private static readonly Guid Company = Guid.Parse("e4500000-0000-4000-8000-0000000000c0");
    private static readonly Guid Owner = Guid.Parse("e4500000-0000-4000-8000-000000000001");
    private static readonly Guid Role = Guid.Parse("e4500000-0000-4000-8000-0000000000e0");
    private static readonly Guid Project = Guid.Parse("e4500000-0000-4000-8000-0000000000f0");
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static IEnumerable<TestCaseData> Rows()
    {
        yield return new TestCaseData(
                ApiToken.Issue(Row, Company, "ci", ApiTokenSecrets.NewSecret(), Owner, Role, Project, null, Now).Token, "API")
            .SetArgDisplayNames("issued");
        yield return new TestCaseData(ApiToken.ForInAppAssistant(Row, Company, Owner, Project, Now), "IN_APP_ASSISTANT")
            .SetArgDisplayNames("in-app");
        yield return new TestCaseData(ApiToken.ForServerAgent(Row, Company, Project, Now), "SERVER_AGENT")
            .SetArgDisplayNames("server agent");
    }

    [TestCaseSource(nameof(Rows))]
    public void Should_CarryTheRowsPurpose_When_APrincipalIsMade(object row, string purpose)
    {
        var token = (ApiToken)row;

        var principal = ApiTokenAuthenticator.PrincipalOf(token);

        Assert.Multiple(() =>
        {
            Assert.That(principal.Purpose, Is.EqualTo(purpose));
            Assert.That(
                (principal.TokenId, principal.CompanyId, principal.OwnerId, principal.RoleId, principal.ProjectId),
                Is.EqualTo((token.Id, token.CompanyId, token.OwnerId, token.RoleId, (Guid?)Project)));
        });
    }
}
