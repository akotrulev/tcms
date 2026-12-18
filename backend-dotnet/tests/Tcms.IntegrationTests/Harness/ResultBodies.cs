namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The body of <c>PATCH …/executions/{executionId}</c>, member by member, as the Java tests built their maps (plan 028 Q3):
/// <c>statusId</c> and <c>comment</c> are always written, a <c>null</c> as an explicit <c>null</c>.
/// </summary>
public static class ResultBodies
{
    public static CaseBody Verdict(Guid? statusId, string? comment = null) =>
        new CaseBody()
            .With("statusId", statusId)
            .With("comment", comment);

    public static CaseBody WithSteps(Guid statusId, params CaseBody[] stepResults) => Verdict(statusId).With("stepResults", stepResults);

    public static CaseBody Step(Guid stepId, Guid statusId) =>
        new CaseBody()
            .With("stepId", stepId)
            .With("statusId", statusId);

    public static CaseBody Step(Guid stepId, Guid statusId, string comment) => Step(stepId, statusId).With("comment", comment);

    public static CaseBody Timed(Guid statusId, string? comment, long? durationMs) =>
        Verdict(statusId, comment).With("durationMs", durationMs);
}
