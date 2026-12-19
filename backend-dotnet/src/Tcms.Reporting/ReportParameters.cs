namespace Tcms.Reporting;

/// <summary>
/// The parameter object a report was asked for, and the one place a bad one is refused — the Java <c>ReportParameters</c>.
/// Plan 031 B3 implements it.
/// </summary>
public sealed class ReportParameters
{
    private ReportParameters()
    {
    }

    /// <summary>Parses the raw JSON text stored on the job; a blank text is an empty object.</summary>
    public static ReportParameters Parse(string json) => throw new NotImplementedException("B3");

    /// <summary>For a report asked for with no parameters.</summary>
    public static ReportParameters None() => throw new NotImplementedException("B3");
}
