using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC1's import clause (TP-015). A class of its own because an import needs a host over a fake source; its name keeps it
/// under the <c>MemberReach</c> filter.
/// </summary>
[TestFixture]
public sealed class MemberReachImportTests : ImportFixture
{
    [Test, Category("AC1"), Category("TP-015"), Category("TC-ROLE-019")]
    public async Task Should_ImportIssues_When_TheCallerIsAMember()
    {
        var milo = await SeedImportProjectAsync("MILO", "Member Imports", "Milo", RoleIds.Member);
        HoldTheStorefront(2);
        var target = await Rows.FirstStatusIdAsync(milo.CompanyId, milo.ProjectId, Cancellation);

        var (accepted, finished) = await new ImportFlow(Api.Imports(milo.Session), Cancellation)
            .RunToTheEndAsync(ImportRequests.Run(milo.ProjectId, target, ImportRequests.Defaults()));

        Assert.Multiple(() =>
        {
            Assert.That(accepted.ProjectId, Is.EqualTo(milo.ProjectId));
            Assert.That(finished.IssuesImported, Is.EqualTo(2));
        });
    }
}
