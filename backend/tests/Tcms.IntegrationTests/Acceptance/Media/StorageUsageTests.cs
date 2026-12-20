using System.Net;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC14 of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c>: the two storage reads (TP-031, TP-032, TP-034).
/// Files are staged through the case-file upload, so B2 can turn these green (plan 035 D27).
/// </summary>
[TestFixture]
public sealed class StorageUsageTests : MediaTest
{
    [Test, Category("AC14"), Category("TP-031")]
    public async Task Should_SumTheCompanyAndEachProjectLargestFirst_When_ACompanyAdminReads()
    {
        var mediaCase = await Flow.CaseAsync(World.Company, World.Project, 1);
        var operationsCase = await Flow.CaseAsync(World.Company, World.OtherProject, 2);
        var umbraCase = await Flow.CaseAsync(World.UmbraCompany, World.UmbraProject, 1);
        await Flow.CaseFileAsync(World.Member.Session, World.Project, mediaCase, 1_000);
        await Flow.CaseFileAsync(World.Member.Session, World.Project, mediaCase, 200);
        await Flow.CaseFileAsync(World.Member.Session, World.OtherProject, operationsCase, 5_000);
        await Flow.CaseFileAsync(World.Outsider.Session, World.UmbraProject, umbraCase, 700);

        var usage = await Api.StorageUsage(World.CompanyAdmin.Session).CompanyAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(usage.TotalBytes, Is.EqualTo(6_200));
            Assert.That(
                usage.Projects.Select(project => (project.ProjectId, project.Name, project.Bytes)),
                Is.EqualTo(new[] { (World.OtherProject, "Operations", 5_000L), (World.Project, "Media", 1_200L) }));
        });
    }

    [Test, Category("AC14"), Category("TP-032")]
    public async Task Should_ReportTheDiskAndEachCompanysTotal_When_TheInstanceAdminReads()
    {
        var mediaCase = await Flow.CaseAsync(World.Company, World.Project, 1);
        var umbraCase = await Flow.CaseAsync(World.UmbraCompany, World.UmbraProject, 1);
        await Flow.CaseFileAsync(World.Member.Session, World.Project, mediaCase, 1_200);
        await Flow.CaseFileAsync(World.Outsider.Session, World.UmbraProject, umbraCase, 700);

        var usage = await Api.StorageUsage(World.InstanceAdmin.Session).InstanceAsync(Cancellation);

        var disk = new DriveInfo(Suite.App.StorageDirectory);
        Assert.Multiple(() =>
        {
            Assert.That(usage.DiskTotalBytes, Is.EqualTo(disk.TotalSize));
            Assert.That(usage.DiskFreeBytes, Is.InRange(1, disk.TotalSize));
            Assert.That(usage.Companies.Single(company => company.CompanyId == World.Company).Bytes, Is.EqualTo(1_200));
            Assert.That(usage.Companies.Single(company => company.CompanyId == World.UmbraCompany).Bytes, Is.EqualTo(700));
            Assert.That(usage.Companies.Single(company => company.CompanyId == World.Company).Name, Is.EqualTo("Seeded Company"));
            Assert.That(usage.Companies.Select(company => company.Bytes), Is.Ordered.Descending);
        });
    }

    [Category("AC14"), Category("TP-032")]
    [TestCase("100", true)]
    [TestCase("0", false)]
    public async Task Should_FlagLowSpace_When_LessThanTheWarningShareIsFree(string warnFreePercent, bool lowSpace)
    {
        await using var host = StorageHost.Start(
            Suite.Postgres.AppConnectionStringPooled, ("Storage:WarnFreePercent", warnFreePercent));
        using var client = host.NewClient();
        var session = host.SessionFor(
            World.InstanceAdmin, await Identity.PermissionVersionAsync(World.InstanceAdmin.Id, Cancellation), Ids.NewId());

        var usage = await client.StorageUsage(session).InstanceAsync(Cancellation);

        Assert.That(usage.LowSpace, Is.EqualTo(lowSpace));
    }

    [Category("AC14"), Category("TP-034")]
    [TestCaseSource(typeof(StorageUsageRows), nameof(StorageUsageRows.RefusedTheCompanyRead))]
    public async Task Should_Answer403_When_TheCallerMayNotReadTheCompanysUsage(Func<MediaWorld, MediaPerson> who)
    {
        var response = await Api.StorageUsage(who(World).Session).CompanyRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
    }

    [Category("AC14"), Category("TP-034")]
    [TestCaseSource(typeof(StorageUsageRows), nameof(StorageUsageRows.RefusedTheInstanceRead))]
    public async Task Should_Answer403_When_TheCallerMayNotReadTheInstancesUsage(Func<MediaWorld, MediaPerson> who)
    {
        var response = await Api.StorageUsage(who(World).Session).InstanceRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
    }
}
