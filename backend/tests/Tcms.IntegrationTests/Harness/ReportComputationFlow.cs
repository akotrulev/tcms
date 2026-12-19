using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.Reporting;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Computes one project's reports as the job runner does (plan 031 Q2): each call is one company scope inside a transaction, the parameters
/// parsed from the JSON text a job stores. Outside a transaction row-level security answers no rows and every "is not listed"
/// assertion would pass for the wrong reason.
/// </summary>
public sealed class ReportComputationFlow(TcmsAppFactory host, ReportingProject at, CancellationToken cancellationToken)
{
    public Task<ReportModel> AggregateAsync(string parameters) =>
        ComputeAsync<IAggregateExecutionReport>(() => ReportParameters.Parse(parameters));

    public Task<ReportModel> RunSummaryAsync(string parameters) =>
        ComputeAsync<IRunSummaryReport>(() => ReportParameters.Parse(parameters));

    public Task<ReportModel> RunSummaryWithNoParametersAsync() =>
        ComputeAsync<IRunSummaryReport>(ReportParameters.None);

    public Task<ReportModel> CoverageAsync(string parameters) =>
        ComputeAsync<ICoverageMatrixReport>(() => ReportParameters.Parse(parameters));

    public Task<ReportModel> CoverageWithNoParametersAsync() =>
        ComputeAsync<ICoverageMatrixReport>(ReportParameters.None);

    /// <summary>The severity ladder the aggregate report ranks by.</summary>
    public Task<IReadOnlyList<StatusKind>> WorstFirstAsync() =>
        new HostUnitOfWork(host).RunAsync(
            at.Company,
            services => Task.FromResult(services.GetRequiredService<IAggregateExecutionReport>().WorstFirst),
            cancellationToken);

    private Task<ReportModel> ComputeAsync<TReport>(Func<ReportParameters> parameters)
        where TReport : IReportComputation =>
        new HostUnitOfWork(host).RunAsync(
            at.Company,
            services => services.GetRequiredService<TReport>().ComputeAsync(at.Project, parameters(), cancellationToken),
            cancellationToken);
}
