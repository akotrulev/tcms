namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The mass-edit requests the bulk tests send, member by member in the order the Java built them: <c>action</c>, <c>caseIds</c>, <c>dryRun</c>,
/// <c>payload</c> (plan 027 Q5). An operation starts as a commit (<c>dryRun: false</c>); <see cref="CaseBody.With"/> turns it into a preview.
/// </summary>
public static class BulkBodies
{
    public static CaseBody Operation(string action, params Guid[] caseIds) =>
        new CaseBody()
            .With("action", action)
            .With("caseIds", caseIds.Select(id => id.ToString("D")).ToArray())
            .With("dryRun", false);

    /// <summary><c>SET_STATUS</c> to <paramref name="status"/>.</summary>
    public static CaseBody SetStatus(string status, params Guid[] caseIds) =>
        Operation("SET_STATUS", caseIds).With("payload", new CaseBody().With("lifecycleStatus", status));

    /// <summary><c>MOVE_TO_SUITE</c> <paramref name="suiteId"/>.</summary>
    public static CaseBody MoveToSuite(Guid suiteId, params Guid[] caseIds) =>
        Operation("MOVE_TO_SUITE", caseIds).With("payload", new CaseBody().With("suiteId", suiteId.ToString("D")));

    /// <summary>The same operation as a preview.</summary>
    public static CaseBody Previewed(CaseBody operation) => operation.With("dryRun", true);

    /// <summary>The body of <c>PUT …/cases/{caseId}/status</c>.</summary>
    public static string Status(string status) => $"{{\"status\":\"{status}\"}}";
}
