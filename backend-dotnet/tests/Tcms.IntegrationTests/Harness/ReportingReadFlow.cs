using Microsoft.Extensions.DependencyInjection;
using Tcms.Reporting;
using Tcms.Repository.Suites;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The report seams' reads (plan 031 Q1), each in one company scope inside a transaction: outside one
/// <c>app.current_company</c> is unset and every "must not see" assertion would pass for the wrong reason.
/// </summary>
public sealed class ReportingReadFlow(TcmsAppFactory host, Guid companyId, CancellationToken cancellationToken)
{
    public Task<IReadOnlyDictionary<Guid, CaseLabel>> CaseLabelsAsync(Guid projectId, params Guid[] caseIds) =>
        InAsync<IExecutionSource, IReadOnlyDictionary<Guid, CaseLabel>>(
            source => source.CaseLabelsAsync(projectId, caseIds, cancellationToken));

    public Task<IReadOnlyDictionary<Guid, int>> CaseVersionNumbersAsync(Guid projectId, params Guid[] versionIds) =>
        InAsync<IExecutionSource, IReadOnlyDictionary<Guid, int>>(
            source => source.CaseVersionNumbersAsync(projectId, versionIds, cancellationToken));

    public Task<IReadOnlyList<QuarantinedCase>> QuarantinedCasesAsync(Guid projectId) =>
        InAsync<IExecutionSource, IReadOnlyList<QuarantinedCase>>(
            source => source.QuarantinedCasesAsync(projectId, cancellationToken));

    public Task<PageHeader?> FindPageAsync(Guid projectId, Guid pageId) =>
        InAsync<IDocumentationSource, PageHeader?>(source => source.FindPageAsync(projectId, pageId, cancellationToken));

    /// <summary>The cases of a suite by <c>repository</c>'s own union, which the rollup's frozen membership is held to.</summary>
    public Task<IReadOnlyList<Guid>> SuiteUnionAsync(Guid projectId, Guid suiteId) =>
        new HostUnitOfWork(host).RunAsync(
            companyId,
            services => services.GetRequiredService<SuiteMembership>()
                .CaseIdsInAsync(companyId, projectId, suiteId, cancellationToken),
            cancellationToken);

    private Task<TResult> InAsync<TService, TResult>(Func<TService, Task<TResult>> read)
        where TService : notnull =>
        new HostUnitOfWork(host).RunAsync(
            companyId, services => read(services.GetRequiredService<TService>()), cancellationToken);
}
