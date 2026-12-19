namespace Tcms.Reporting;

/// <summary>One report type: the Java <c>ReportComputation</c>. It knows nothing about formats, jobs or HTTP.</summary>
public interface IReportComputation
{
    /// <summary>The stable wire identifier, lowercase snake case.</summary>
    string Type { get; }

    /// <summary>One sentence on what the report is, for its header.</summary>
    string Description { get; }

    /// <summary>A computation that reads the projection has to say so; one that reads the tables keeps the default.</summary>
    DataFreshness Freshness => DataFreshness.Live;

    /// <summary>
    /// The model, computed inside the caller's transaction with the company already in context. Parameters that describe
    /// nothing computable are refused with <see cref="ArgumentException"/>.
    /// </summary>
    Task<ReportModel> ComputeAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken);
}
