using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>
/// What this server can produce — the Java <c>ReportCapabilitiesView</c>, answered as the contract's
/// <see cref="ReportCapabilities"/>. A format is offered when it has a renderer and a caller may ask for it; the types are
/// the registry's own.
/// </summary>
internal static class ReportCapabilitiesView
{
    // The contract's `generate` enum, which neither the renderers (they write JSON) nor ReportFormat (CSV, XLSX) gives.
    private static readonly ReportFormat[] Askable = [ReportFormat.PDF, ReportFormat.MD, ReportFormat.HTML];

    public static ReportCapabilities Of(IReadOnlyList<ReportFormat> supported, IReadOnlyList<string> types) =>
        new(
            [
                .. Askable.Where(supported.Contains)
                    .Select(format => format.ToString())
                    .Order(StringComparer.Ordinal)
                    .Select(ContractEnum.Parse<Formats>),
            ],
            types);
}
