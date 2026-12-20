namespace Tcms.IntegrationTests.Harness;

/// <summary>The bodies the ingestion tests post, member by member (plan 028 Q5): what the Java test built as maps.</summary>
public static class IngestionBodies
{
    /// <summary>A JUnit post of build 4412; with no <paramref name="runId"/> it opens a run for what it matches.</summary>
    public static CaseBody Junit(string report, Guid? runId = null) =>
        new CaseBody()
            .With("format", "JUNIT")
            .With("report", report)
            .With("runId", runId?.ToString("D"))
            .With("buildNumber", "4412");

    /// <summary>The confirmation that <paramref name="testName"/> means the case.</summary>
    public static CaseBody Mapping(string testName, Guid caseId) =>
        new CaseBody()
            .With("testName", testName)
            .With("caseId", caseId.ToString("D"));
}
