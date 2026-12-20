namespace Tcms.IntegrationTests.Harness;

/// <summary>The body of <c>POST …/executions/{executionId}/defects</c> (plan 028 Q3).</summary>
public static class DefectBodies
{
    public static CaseBody Link(string externalKey, string url) =>
        new CaseBody()
            .With("externalKey", externalKey)
            .With("url", url);
}
