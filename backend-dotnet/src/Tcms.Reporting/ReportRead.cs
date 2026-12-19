namespace Tcms.Reporting;

/// <summary>What a gated report read came to: the Java <c>ReportReadService.Outcome</c>.</summary>
public abstract record ReportRead<T>
{
    private ReportRead()
    {
    }

    public sealed record NotFound : ReportRead<T>;

    public sealed record Forbidden : ReportRead<T>;

    public sealed record Found(T Value) : ReportRead<T>;
}
