namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the documentation tests meet the module's own types (plan 029 Q1, 025 D32): the Java <c>DocPageEndpointTest</c> autowired
/// <c>DocReviewImpact</c>. The type does not exist until plan 029's B2, which binds this body to the documentation
/// <c>IReviewImpactSource</c> in a scope of <paramref name="host"/> set to the company, editing no test file.
/// </summary>
public static class DocumentationBinding
{
    /// <summary>The DRAFT documentation pages of <paramref name="projectId"/>, as the review impact source counts them.</summary>
    public static Task<int> DraftDocPagesAsync(TcmsAppFactory host, Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException("B2");
    }
}
