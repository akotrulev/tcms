using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC12's quarantine clause (TP-033, TC-ROLE-047). Plan 034 D20: the product has no quarantine folder and no rule that
/// confines a CI credential's new cases to one, so this stays red and no task's gate names this class.
/// </summary>
[TestFixture]
public sealed class QuarantineRuleTests : TwoRolesTest
{
    [Test, Category("AC12"), Category("TP-033"), Category("TC-ROLE-047")]
    public async Task Should_Answer403_When_ACiCredentialAddsACaseToAnOrdinarySuite()
    {
        var suite = await Content.SuiteAsync();
        var token = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Mara.Id, RoleIds.AutomationService, World.Alpha, "alpha-ci", token, Cancellation);

        var created = await Api.Cases(token.Secret).CreateJsonRawAsync(
            World.Alpha, CaseBody.NewCase("CI stray case", suite), null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), created.Content);
    }
}
