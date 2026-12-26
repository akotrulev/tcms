using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Http.Telemetry;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.Jobs;

/// <summary>
/// The only way a job gets a company (plan 025 §5): a fresh DI scope per company, its <see cref="CompanyContext"/>
/// set before the work runs, disposed after. It replaces the Java <c>CompanyContextTaskDecorator</c> — a scope
/// starts with no company, so a job that forgets one fails loudly at the connection instead of reading zero rows.
/// </summary>
/// <remarks>
/// <para><strong>The loop is not an optimisation; it is the only way a job sees anything.</strong> Company-owned
/// tables are under <c>FORCE ROW LEVEL SECURITY</c>, so one query for every due row in the instance returns zero rows.
/// <c>company</c> is not under RLS, which is what lets the loop read it first, in an instance scope.</para>
/// <para>One scope per company, never a transaction spanning the loop: that would change <c>app.current_company</c>
/// inside itself. Suspended companies are visited too — suspension is reversible, and work recorded before it still
/// describes something that happened.</para>
/// </remarks>
public sealed partial class CompanyJobScope(IServiceScopeFactory scopes, ILogger<CompanyJobScope> logger)
{
    /// <summary>
    /// Runs <paramref name="work"/> once per company, each in its own scope set to that company. One company's
    /// failure is logged with its id, counted (<c>tcms.job.company.failed</c>, no id) and the loop moves on;
    /// cancellation ends the pass.
    /// </summary>
    public async Task<CompanyJobRun> ForEachCompanyAsync(
        Func<IServiceProvider, CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        var companies = await CompanyIdsAsync(cancellationToken);
        return await RunEachAsync(companies, work, cancellationToken);
    }

    /// <summary>
    /// Runs <paramref name="work"/> in a fresh scope set to <paramref name="companyId"/>, inside a <c>job.company</c> span
    /// carrying the company; its exception is the caller's, and marks the span failed unless it is shutdown.
    /// </summary>
    public async Task RunInCompanyAsync(
        Guid companyId, Func<IServiceProvider, CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        await RequestConnection.ReleaseAsync();
        using var activity = TenancyTelemetry.Source.StartActivity(TenancyTelemetry.JobCompanySpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
            await work(scope.ServiceProvider, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One company's failure (a lock timeout, a broken row) must not cost every company after it; it is logged with the company id and counted. Shutdown is rethrown first.")]
    internal async Task<CompanyJobRun> RunEachAsync(
        IReadOnlyList<Guid> companies, Func<IServiceProvider, CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        var failed = 0;
        foreach (var companyId in companies)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await RunInCompanyAsync(companyId, work, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception failure)
            {
                failed++;
                TenancyTelemetry.JobCompanyFailed.Add(1);
                LogCompanyFailed(failure, companyId);
            }
        }

        return new CompanyJobRun(companies.Count, failed);
    }

    /// <summary>
    /// Every company, oldest first: for a job that stops at the first company with work, and visits each through
    /// <see cref="RunInCompanyAsync"/>.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> CompanyIdsAsync(CancellationToken cancellationToken)
    {
        await RequestConnection.ReleaseAsync();
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();
        return await scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<Company>()
            .AsNoTracking()
            .OrderBy(company => company.CreatedAt)
            .ThenBy(company => company.Id)
            .Select(company => company.Id)
            .ToListAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Company job failed for company {CompanyId}; carrying on with the next company")]
    private partial void LogCompanyFailed(Exception failure, Guid companyId);
}
