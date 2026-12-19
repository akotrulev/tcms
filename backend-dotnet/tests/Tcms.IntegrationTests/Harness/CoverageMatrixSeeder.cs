namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of the Java <c>CoverageMatrixReportTest</c>: the Payments specification, its blocks written in reading order, and
/// four cases — TC-1 passed, TC-2 failed, TC-3 never run, TC-4 failed and then passed — linked to its statements by
/// <c>VERIFIES</c> and by the two relationships that are not coverage; a sibling company with a page of its own.
/// </summary>
public sealed class CoverageMatrixSeeder(Seed seed)
{
    private static readonly DateTimeOffset Base = new(2026, 4, 6, 9, 0, 0, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<CoverageMatrixWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("CVAC", cancellationToken);
        var umbra = await reporting.ProjectAsync("CVUM", cancellationToken);
        var suite = await reporting.SuiteAsync(acme, 1, "Refunds", cancellationToken);
        var green = await CaseAsync(acme, 1, suite, "Full refund is credited", cancellationToken);
        var red = await CaseAsync(acme, 2, suite, "Partial refund rounds down", cancellationToken);
        var neverRun = await CaseAsync(acme, 3, suite, "Expired card is rejected", cancellationToken);
        var repaired = await CaseAsync(acme, 4, suite, "Payout schedule is honoured", cancellationToken);

        var spec = await PageAsync(acme, new PageRow("DOC-1", 1, "p1", "Payments"), "PUBLISHED", 4, cancellationToken);
        var unlinked = await PageAsync(acme, new PageRow("DOC-2", 2, "p2", "Shipping"), "DRAFT", 1, cancellationToken);
        var prose = await PageAsync(acme, new PageRow("DOC-3", 3, "p3", "Charter"), "DRAFT", 1, cancellationToken);

        var preamble = await BlockAsync(acme, spec, new(0, "list", "Every amount is in minor units.", 1), cancellationToken);
        await BlockAsync(
            acme, spec, new(1, "paragraph", "This document specifies the payments domain."), cancellationToken);
        await BlockAsync(acme, spec, new(2, "heading", "Refunds", 1), cancellationToken);
        var fullRefund = await BlockAsync(
            acme, spec, new(3, "list", "A full refund credits the original payment method.", 1), cancellationToken);
        var partial = await BlockAsync(
            acme, spec, new(4, "list", "A partial refund rounds down to the nearest minor unit.", 1), cancellationToken);
        var expired = await BlockAsync(
            acme, spec, new(5, "list", "A refund to an expired card is rejected.", 1), cancellationToken);
        var linkedParagraph = await BlockAsync(
            acme, spec, new(6, "paragraph", "Refunds settle within three working days."), cancellationToken);
        await BlockAsync(acme, spec, new(7, "heading", "Payouts", 2), cancellationToken);
        var schedule = await BlockAsync(
            acme, spec, new(8, "list", "Payouts run on the schedule the merchant chose.", 1), cancellationToken);
        await BlockAsync(acme, spec, new(9, "heading", "Disputes", 2), cancellationToken);
        await BlockAsync(acme, unlinked, new(0, "list", "Parcels are tracked end to end.", 1), cancellationToken);
        await BlockAsync(
            acme, prose, new(0, "paragraph", "This charter has no verifiable statements."), cancellationToken);

        (Guid Block, Guid Case, string Relationship)[] links =
        [
            (fullRefund, green, "VERIFIES"),
            (partial, green, "VERIFIES"),
            (partial, red, "VERIFIES"),
            (expired, neverRun, "REFERENCES"),
            (expired, red, "DERIVED_FROM"),
            (schedule, repaired, "VERIFIES"),
            (linkedParagraph, neverRun, "VERIFIES"),
            (preamble, green, "VERIFIES"),
            (fullRefund, green, "VERIFIES"),
        ];
        foreach (var link in links)
        {
            await seed.DocLinkAsync(acme.Company, link.Block, "TEST_CASE", link.Case, link.Relationship, cancellationToken);
        }

        var firstPass = await reporting.RunAsync(acme, 1, null, cancellationToken);
        var retest = await reporting.RunAsync(acme, 2, null, cancellationToken);
        ResultRow[] results =
        [
            new(firstPass, green, "Passed", Base),
            new(firstPass, red, "Failed", Base.AddSeconds(60)),
            new(firstPass, repaired, "Failed", Base.AddSeconds(120)),
            new(retest, repaired, "Passed", Base.AddSeconds(3600)),
        ];
        foreach (var result in results)
        {
            await reporting.ResultAsync(acme, result, cancellationToken);
        }

        var umbraSuite = await reporting.SuiteAsync(umbra, 1, "Root", cancellationToken);
        var umbraCase = await CaseAsync(umbra, 1, umbraSuite, "Umbra's own case", cancellationToken);
        var umbraPage = await PageAsync(
            umbra, new PageRow("DOC-1", 1, "p1", "Umbra's specification"), "PUBLISHED", 1, cancellationToken);
        var umbraBlock = await BlockAsync(umbra, umbraPage, new(0, "list", "Umbra's own statement.", 1), cancellationToken);
        await seed.DocLinkAsync(umbra.Company, umbraBlock, "TEST_CASE", umbraCase, "VERIFIES", cancellationToken);
        var umbraRun = await reporting.RunAsync(umbra, 1, null, cancellationToken);
        await reporting.ResultAsync(umbra, new ResultRow(umbraRun, umbraCase, "Passed", Base), cancellationToken);

        return new CoverageMatrixWorld
        {
            Acme = acme,
            Umbra = umbra,
            Spec = spec,
            UnlinkedPage = unlinked,
            ProsePage = prose,
            UmbraPage = umbraPage,
        };
    }

    private Task<Guid> CaseAsync(
        ReportingProject at, long number, Guid suiteId, string title, CancellationToken cancellationToken) =>
        reporting.CaseAsync(at, new CaseRow($"TC-{number}", number, title) { SuiteId = suiteId }, cancellationToken);

    private async Task<Guid> PageAsync(
        ReportingProject at, PageRow row, string status, int versionNo, CancellationToken cancellationToken)
    {
        var page = await seed.PublishedPageAsync(at.Company, at.Project, row, cancellationToken);
        await seed.PageStandingAsync(at.Company, page, status, versionNo, cancellationToken);
        return page;
    }

    private Task<Guid> BlockAsync(ReportingProject at, Guid pageId, BlockRow row, CancellationToken cancellationToken) =>
        seed.DocBlockAsync(at.Company, pageId, row, cancellationToken);
}
