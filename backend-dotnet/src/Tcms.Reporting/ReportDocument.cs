namespace Tcms.Reporting;

/// <summary>
/// What a renderer is given — the Java <c>ReportDocument</c>: the job's header and the computation's model, as one value so
/// that no format can render a report without saying what it is of.
/// </summary>
public sealed record ReportDocument(ReportHeader Header, ReportModel Report)
{
    /// <summary>
    /// The one header block every format prints: the job's provenance, then the selection, then the report's own metadata.
    /// A selection entry is prefixed because the client names it, and could name it <c>Company</c>.
    /// </summary>
    public IReadOnlyList<ReportModel.Entry> HeaderBlock() =>
    [
        .. Header.Entries(),
        .. Header.Selection.Select(entry => new ReportModel.Entry($"Selection — {entry.Label}", entry.Value)),
        .. Report.Metadata,
    ];
}
