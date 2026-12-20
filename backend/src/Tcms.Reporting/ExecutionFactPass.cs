using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Tenancy.Jobs;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>ExecutionFactScheduler</c>'s loop: per company, facts then rollups, each in a transaction of its own. One
/// company's failure is <see cref="CompanyJobScope"/>'s to log and count; the others still run.
/// </summary>
internal sealed partial class ExecutionFactPass(CompanyJobScope companies, ILogger<ExecutionFactPass> logger) : IExecutionFactPass
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var run = await companies.ForEachCompanyAsync(RefreshCompanyAsync, cancellationToken);
        LogFinished(run.Companies, run.Failed);
    }

    /// <param name="company">A scope already set to one company.</param>
    internal static async Task RefreshCompanyAsync(IServiceProvider company, CancellationToken cancellationToken)
    {
        await company.GetRequiredService<IExecutionFactRefresh>().RefreshAsync(cancellationToken);
        await company.GetRequiredService<IRollupRefresh>().RefreshAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Execution-fact refresh finished for {Companies} companies, {Failed} of them failed")]
    private partial void LogFinished(int companies, int failed);
}
