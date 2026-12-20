using Microsoft.Extensions.DependencyInjection;
using Tcms.Execution;
using Tcms.Repository.Suites;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The two implementations of "what is in this suite", each called in a unit of work of the host (plan 028 Q4):
/// <c>execution</c>'s <see cref="ICaseFacts"/> and <c>repository</c>'s <c>SuiteMembership</c> (opened by D14).
/// </summary>
public sealed class SuiteScopeFlow(TcmsAppFactory host)
{
    public Task<IReadOnlyList<Guid>> ViaExecutionAsync(Guid companyId, Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        new HostUnitOfWork(host).RunAsync(
            companyId,
            services => services.GetRequiredService<ICaseFacts>().CaseIdsInSuiteAsync(projectId, suiteId, cancellationToken),
            cancellationToken);

    public Task<IReadOnlyList<Guid>> ViaRepositoryAsync(Guid companyId, Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        new HostUnitOfWork(host).RunAsync(
            companyId,
            services => services.GetRequiredService<SuiteMembership>().CaseIdsInAsync(companyId, projectId, suiteId, cancellationToken),
            cancellationToken);
}
