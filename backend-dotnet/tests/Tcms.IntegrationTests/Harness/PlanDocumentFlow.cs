using System.Net;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Giving a plan its document the only way it gets one: somebody writes a page, then the plan adopts it (plan 029 Q1).</summary>
public sealed class PlanDocumentFlow(ApiClient api, string token, CancellationToken cancellationToken)
{
    /// <summary>A page of <see cref="DocPageBodies.Specification"/> adopted by <paramref name="planId"/>, as the plan then serves it.</summary>
    public async Task<DocPage> StartAsync(Guid projectId, Guid planId)
    {
        var page = await api.DocPages(token).CreateAsync(projectId, DocPageBodies.Specification(), cancellationToken);
        var linked = await api.Plans(token).LinkDocumentRawAsync(projectId, planId, DocPageBodies.PlanDocument(page.Id), cancellationToken);
        Assert.That(linked.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/plans/{planId}/document: {linked.Content}");
        return ApiClient.Deserialize<DocPage>(linked);
    }
}
