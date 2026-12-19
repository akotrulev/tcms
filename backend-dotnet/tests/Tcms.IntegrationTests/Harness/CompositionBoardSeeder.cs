namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of the Java <c>work.BoardCompositionTest</c> (plan 030 Q3): two projects, and on the first an unrecorded execution
/// and an open review, both Dana's.
/// </summary>
public sealed class CompositionBoardSeeder(Seed seed, CancellationToken cancellationToken)
{
    public async Task<CompositionBoardWorld> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var storefront = await seed.TrackerProjectAsync(company, "ACME", "Acme Storefront", cancellationToken);
        var portal = await seed.TrackerProjectAsync(company, "BERG", "Bergstrom Portal", cancellationToken);
        var dana = await seed.TrackerMemberAsync(company, "Dana Diaz", RoleIds.TestLead, [storefront, portal], cancellationToken);
        var mira = await seed.TrackerMemberAsync(company, "Mira Okafor", RoleIds.TestLead, [storefront], cancellationToken);

        var suite = await seed.SuiteAsync(company, storefront, new SuiteRow("TS-1", 1, "Root", "APPROVED"), cancellationToken);
        var toRun = await seed.WorkCaseAsync(company, storefront, suite, "TC-1", 1, dana, cancellationToken);
        var toReview = await seed.WorkCaseAsync(company, storefront, suite, "TC-2", 2, dana, cancellationToken);
        var run = await seed.WorkRunAsync(company, storefront, "TR-1", 1, "IN_PROGRESS", cancellationToken);
        await seed.AssignedExecutionAsync(company, storefront, run, toRun, dana, cancellationToken);
        var review = await seed.ReviewRowAsync(company, storefront, "CASE", toReview, "IN_REVIEW", mira, cancellationToken);
        await seed.AskReviewerAsync(company, review, dana, mira, cancellationToken);
        return new CompositionBoardWorld(company, storefront, portal, dana, mira);
    }
}
