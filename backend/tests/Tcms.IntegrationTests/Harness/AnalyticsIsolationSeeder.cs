namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Stages the Java <c>AnalyticsIsolationTest</c> fixture (plan 031 Q3) with fresh ids per test: two original-scope issues, one
/// of them finished, one added a fortnight after the release row existed, and one finished issue of another company.
/// </summary>
public sealed class AnalyticsIsolationSeeder(Seed seed)
{
    public async Task<AnalyticsIsolationWorld> SeedAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var releaseCreated = DateTimeOffset.FromUnixTimeSeconds(now.AddDays(-30).ToUnixTimeSeconds());
        var filed = releaseCreated.AddDays(-60);

        var acme = await seed.TrackerCompanyAsync(cancellationToken);
        var rival = await seed.TrackerCompanyAsync(cancellationToken);
        var project = await seed.TrackerProjectAsync(acme, "ANAA", "Acme Storefront", cancellationToken);
        var rivalProject = await seed.TrackerProjectAsync(rival, "ANAR", "Rival Portal", cancellationToken);
        var dana = await seed.TrackerMemberAsync(acme, "Dana Test", RoleIds.Member, [project], cancellationToken);
        var release = await seed.DatedReleaseAsync(acme, project, "2.4", releaseCreated, cancellationToken);

        await seed.IssueFactAsync(
            acme,
            project,
            new DeliveryIssueRow("ANAA-1", "Original, done", "DONE", filed)
            {
                ReleaseId = release,
                ReleaseAssignedAt = releaseCreated.AddHours(-1),
                DoneAt = releaseCreated.AddDays(3),
                ReleaseIncludedAt = releaseCreated.AddDays(3),
            },
            cancellationToken);
        await seed.IssueFactAsync(
            acme,
            project,
            new DeliveryIssueRow("ANAA-2", "Original, open", "IN_PROGRESS", filed)
            {
                ReleaseId = release,
                ReleaseAssignedAt = releaseCreated.AddHours(-1),
            },
            cancellationToken);
        await seed.IssueFactAsync(
            acme,
            project,
            new DeliveryIssueRow("ANAA-3", "Added late", "NOT_STARTED", filed)
            {
                ReleaseId = release,
                ReleaseAssignedAt = releaseCreated.AddDays(14),
            },
            cancellationToken);
        await seed.IssueFactAsync(
            rival,
            rivalProject,
            new DeliveryIssueRow("ANAR-1", "Not yours", "DONE", filed) { DoneAt = releaseCreated },
            cancellationToken);

        return new AnalyticsIsolationWorld(acme, project, rivalProject, release, dana);
    }
}
