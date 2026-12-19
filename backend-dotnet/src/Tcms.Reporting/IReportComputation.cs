namespace Tcms.Reporting;

/// <summary>One report type: the Java <c>ReportComputation</c>. It knows nothing about formats, jobs or HTTP.</summary>
public interface IReportComputation
{
    /// <summary>The stable wire identifier, lowercase snake case.</summary>
    string Type { get; }

    /// <summary>
    /// The model, computed inside the caller's transaction with the company already in context. Parameters that describe
    /// nothing computable are refused with <see cref="ArgumentException"/>.
    /// </summary>
    Task<ReportModel> ComputeAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken);
}
