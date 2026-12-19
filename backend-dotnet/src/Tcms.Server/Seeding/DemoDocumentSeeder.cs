using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Pages;
using Tcms.Reporting;

namespace Tcms.Server.Seeding;

/// <summary>A project's documentation tree, its catalogue artifacts and one generated report.</summary>
public sealed partial class DemoDocumentSeeder(
    IDocPageWriteService pages,
    IArtifactWriteService artifacts,
    IReportJobService reportJobs,
    IReportJobRunner reportRunner,
    ILogger<DemoDocumentSeeder> logger)
{
    private const string Heading = "HEADING";
    private const string Paragraph = "PARAGRAPH";

    /// <summary>A two-level tree with every block type on it, one page published and the rest drafts.</summary>
    public async Task DocumentationAsync(
        DemoCast cast, Guid projectId, bool full, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        var parent = await PageAsync(cast, projectId, "Test approach", null, Approach(), report, cancellationToken);
        if (parent is not { } parentId)
        {
            return;
        }

        await pages.SetStatusAsync(cast.Lead, projectId, parentId, new DocPageStatusBody("PUBLISHED"), cancellationToken);

        await PageAsync(
            cast,
            projectId,
            "Entry and exit criteria",
            parentId,
            [
                Block(Paragraph, "A build enters test when it deploys clean and the smoke suite passes. It leaves when the exit "
                    + "criteria on the release plan are met, or when somebody signs off on why they are not."),
            ],
            report,
            cancellationToken);

        if (full)
        {
            await PageAsync(
                cast,
                projectId,
                "Environments — draft",
                parentId,
                [Block(Paragraph, "Still being written. Staging, the payments sandbox and what each of them can and cannot do.")],
                report,
                cancellationToken);
        }

        report.Line(label, "a documentation tree, one page published and one still a draft");
    }

    /// <summary>Catalogue artifacts, of the kind that needs no file behind it.</summary>
    public async Task ArtifactsAsync(
        DemoCast cast, Guid projectId, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        await ArtifactAsync(
            cast,
            projectId,
            ExternalUrl(
                "Standards",
                "Northwind accessibility standard (WCAG 2.2 AA)",
                "The standard the accessibility sweep is judged against.",
                "https://standards.northwind.test/accessibility"),
            report,
            cancellationToken);
        await ArtifactAsync(
            cast,
            projectId,
            ExternalUrl(
                "Reference",
                "Payments sandbox test cards",
                "Which card number produces which decline reason.",
                "https://docs.payments.test/sandbox/cards"),
            report,
            cancellationToken);
        report.Line(label, "two catalogue artifacts");
    }

    /// <summary>Requested and then drained here: a command line run exits long before the scheduled worker's first tick.</summary>
    public async Task ReportsAsync(
        DemoCast cast, Guid projectId, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        var outcome = await reportJobs.RequestAsync(
            cast.Lead,
            projectId,
            null,
            "aggregate_execution",
            "HTML",
            "{}",
            DemoIdempotency.Key(projectId, "report", "aggregate"),
            cancellationToken);
        if (outcome is not ReportJobRequest.Accepted)
        {
            report.Note($"report job was refused: {outcome.GetType().Name}");
            return;
        }

        var generated = await reportRunner.RunPendingJobsAsync(cancellationToken);
        report.Line(label, $"{generated} generated report{(generated == 1 ? "" : "s")}");
    }

    private static DocBlockBody[] Approach() =>
    [
        new(null, Heading, 1, "How we test this product", null, null),
        Block(Paragraph, "Risk-based, and biased towards the paths that carry money. Everything below the checkout line is "
            + "regression-tested on every release; everything above it is tested when it changes."),
        new(null, Heading, 2, "What we automate", null, null),
        Block("LIST", "Anything run more than twice a release\nAnything whose failure is silent\n"
            + "Nothing that needs a human to judge whether it looks right"),
        new(
            null,
            "TABLE",
            null,
            "",
            [
                ["Area", "Owner", "Cadence"],
                ["Checkout", "Storefront Squad", "Every build"],
                ["Search", "Storefront Squad", "Nightly"],
                ["Account", "Quality Engineering", "Weekly"],
            ],
            null),
        Block("CODE", "npm run test:e2e -- --project=checkout --reporter=junit"),
    ];

    private static DocBlockBody Block(string type, string text) => new(null, type, null, text, null, null);

    private static ArtifactBody ExternalUrl(string category, string title, string description, string url) =>
        new("PROJECT", null, category, "EXTERNAL_URL", title, description, null, url, null, false, null);

    private async Task<Guid?> PageAsync(
        DemoCast cast,
        Guid projectId,
        string title,
        Guid? parentId,
        IReadOnlyList<DocBlockBody> blocks,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        var outcome = await pages.CreateAsync(
            cast.Lead,
            projectId,
            new DocPageBody(title, parentId, blocks),
            DemoIdempotency.Key(projectId, "doc", title),
            cancellationToken);
        if (outcome is DocPageWrite.Created created)
        {
            return created.View.Id;
        }

        var why = outcome is DocPageWrite.Invalid invalid ? $"Invalid {DemoRefusals.Fields(invalid.Errors)}" : outcome.GetType().Name;
        Refuse(report, DemoElement.DocPage, $"Doc page '{title}' was refused: {why}");
        return null;
    }

    private async Task ArtifactAsync(
        DemoCast cast, Guid projectId, ArtifactBody body, DemoSeedReport report, CancellationToken cancellationToken)
    {
        var outcome = await artifacts.CreateAsync(
            cast.Lead, projectId, body, DemoIdempotency.Key(projectId, "artifact", body.Title ?? ""), cancellationToken);
        if (outcome is not ArtifactWrite.Created)
        {
            Refuse(report, DemoElement.Artifact, $"Artifact '{body.Title}' was refused: {outcome.GetType().Name}");
        }
    }

    private void Refuse(DemoSeedReport report, string element, string refusal)
    {
        LogRefused(refusal);
        report.Refusal(element, refusal);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo seed: {Refusal}")]
    private partial void LogRefused(string refusal);
}
