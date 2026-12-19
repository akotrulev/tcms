namespace Tcms.Integration;

/// <summary>
/// <c>Tcms:Integration:Outbound</c> — the Java <c>OutboundProperties</c>. Off by default: an operator who runs a tracker on a
/// private address says so.
/// </summary>
internal sealed class OutboundOptions
{
    public const string SectionName = "Tcms:Integration:Outbound";

    public bool AllowPrivateHosts { get; set; }
}
