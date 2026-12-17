using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Provisioning;

/// <summary>
/// <c>export-company</c> — the Java <c>ExportCompanyCommand</c>. Exit 0 is a complete archive, 3 an archive with rows whose
/// bytes are gone, 1 no file at all: an offboarding script must tell the three apart.
/// </summary>
internal sealed class ExportCompanyCommand(CompanyLookup companies, ChildScopes scopes) : IOperatorCommand
{
    public string Name => OperatorCommands.ExportCompany;

    public string SpanName => ProvisioningTelemetry.ExportCompanySpan;

    public string Usage => """
        Usage:
          export-company --slug=<slug> --out=<path to a .zip>

        Writes one company's entire dataset — every company-owned table, plus the evidence,
        report and raw-ingestion files those rows name — to a single zip archive. For
        offboarding a client and for answering a data-protection request.

        READ-ONLY. Nothing in the database is changed, and running it twice is safe.

        What the archive does NOT contain, deliberately: password hashes, API-token digests,
        invitation digests, notification-channel secrets and identity-provider client secrets
        and bind passwords. manifest.json lists every redaction and every table left out, with
        the reason. See the self-hosting runbook.

        The file appears at --out only if the export finished. A partial run leaves
        <out>.partial instead, which is a diagnosis rather than a deliverable.

        Exit 3 means an archive was written and something it references is missing from disk;
        manifest.json names each one. Exit 1 means no file was written at all.

        """;

    public async Task<OperatorAnswer> RunAsync(OperatorOptions options, CancellationToken cancellationToken)
    {
        var (slug, archivePath) = Parse(options);
        if (await companies.BySlugAsync(slug, cancellationToken) is not { } company)
        {
            return new OperatorAnswer(OperatorExitCodes.Failed, [$"No company on this instance has the slug '{slug}'."]);
        }

        try
        {
            return Report(await scopes.InCompanyAsync(
                company.Id,
                services => services.GetRequiredService<ExportCompanyService>().ExportAsync(company, archivePath, cancellationToken)));
        }
        catch (ExportRefusedException refusal)
        {
            return new OperatorAnswer(OperatorExitCodes.Failed, [refusal.Message]);
        }
    }

    /// <summary>No default for <c>--out</c>: a guessed path is an archive of client data where nobody chose to put it.</summary>
    internal static (string Slug, string ArchivePath) Parse(OperatorOptions options) =>
        (options.Required("slug"), options.Required("out"));

    /// <summary>The unreferenced count is printed even at zero: a number seen on every run is one noticed when it changes.</summary>
    internal static OperatorAnswer Report(ExportCompanyResult result)
    {
        IReadOnlyList<string> summary =
        [
            $"Archive: {result.Archive} ({result.Bytes} bytes)",
            $"  {result.Tables} tables, {result.Rows} rows",
            $"  {result.Files} files",
            $"  {result.Orphans} unreferenced file(s) under this company's prefix, listed in manifest.json and NOT archived",
        ];
        return result.IsComplete
            ? new OperatorAnswer(OperatorExitCodes.Ok, summary)
            : new OperatorAnswer(OperatorExitCodes.Incomplete,
            [
                .. summary,
                "",
                $"INCOMPLETE — {result.Missing.Count} row(s) name bytes that are not on disk. The archive was written anyway and "
                    + "manifest.json lists each one; this is the best available copy, not a complete one.",
                .. result.Missing.Select(blob => $"  {blob.Table} {blob.Id}"),
            ]);
    }
}
