using Microsoft.Extensions.DependencyInjection;
using Tcms.Documentation;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the documentation tests meet the module's own types (plan 029 Q1, 025 D32): the Java <c>DocPageEndpointTest</c> autowired
/// <c>DocReviewImpact</c>. It is internal to the module, so this reaches it as the documentation <c>IReviewImpactSource</c> in a scope
/// of the host set to the company (bound by plan 029's B2).
/// </summary>
public static class DocumentationBinding
{
    /// <summary>The DRAFT documentation pages of <paramref name="projectId"/>, as the review impact source counts them.</summary>
    public static async Task<int> DraftDocPagesAsync(TcmsAppFactory host, Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        var source = scope.ServiceProvider.GetServices<IReviewImpactSource>()
            .Single(found => found.GetType().Assembly == typeof(DocumentationServiceCollectionExtensions).Assembly);
        return await source.DraftDocPagesAsync(projectId, cancellationToken);
    }
}
