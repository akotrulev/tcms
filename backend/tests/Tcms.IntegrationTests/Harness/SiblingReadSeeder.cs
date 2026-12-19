namespace Tcms.IntegrationTests.Harness;

public sealed class SiblingReadSeeder(Seed seed)
{
    private readonly ReportingSeeder reporting = new(seed);

    public async Task<SiblingReadWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var home = await reporting.ProjectAsync("SPRH", cancellationToken);
        var sibling = await reporting.ProjectOfAsync(home.Company, "SPRS", cancellationToken);
        var decider = await seed.UserAsync(cancellationToken);
        var homeSuite = await reporting.SuiteAsync(home, 1, "Root", cancellationToken);
        var siblingSuite = await reporting.SuiteAsync(sibling, 2, "Root", cancellationToken);

        // Case keys are sequential per company, so the sibling's key and title resolve perfectly well on their own.
        var homeCase = await reporting.CaseAsync(
            home, new CaseRow("TC-1", 1, "Home's own case") { SuiteId = homeSuite }, cancellationToken);
        var siblingCase = await reporting.CaseAsync(
            sibling, new CaseRow("TC-2", 2, "The sibling's case") { SuiteId = siblingSuite }, cancellationToken);

        await seed.PublishedPageAsync(
            home.Company, home.Project, new PageRow("SPRH-1", 1, "sprhome", "Home's specification"), cancellationToken);
        var siblingPage = await seed.PublishedPageAsync(
            sibling.Company,
            sibling.Project,
            new PageRow("SPRS-1", 2, "sprsibling", "The sibling's specification"),
            cancellationToken);
        await seed.CaseFlakeAsync(
            sibling.Company, sibling.Project, siblingCase, FlakeRow.QuarantinedOnly(decider), cancellationToken);

        return new SiblingReadWorld
        {
            Home = home,
            Sibling = sibling,
            HomeCase = homeCase,
            SiblingCase = siblingCase,
            SiblingPage = siblingPage,
        };
    }
}
