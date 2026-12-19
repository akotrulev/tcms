using System.Net;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The arrangements the execution tests make through the real endpoints (plan 028 Q3).</summary>
public sealed class ExecutionFlow(ApiClient api, CancellationToken cancellationToken)
{
    /// <summary>
    /// A <c>GHERKIN</c> case of three steps through <c>POST /cases</c>: the first with a doc string, the second with a table,
    /// the third with neither.
    /// </summary>
    public async Task<Guid> GherkinCaseAsync(string token, Guid projectId, Guid suiteId, string title)
    {
        var steps = new[]
        {
            CaseBody.GherkinStep(null, "GIVEN", "a settled payment of 10.01 EUR").With("docString", "settled at 10.01 EUR, card ending 4242"),
            CaseBody.GherkinStep(null, "WHEN", "the merchant refunds these")
                .With("dataTable", new[] { new[] { "half", "rounds to" }, new[] { "5.005", "5.01" } }),
            CaseBody.GherkinStep(null, "THEN", "the refunded amount rounds to 5.01 EUR"),
        };
        var body = CaseBody.NewCase(title, suiteId)
            .With("stepFormat", "GHERKIN")
            .With("steps", steps);
        var created = await api.Cases(token).CreateJsonAsync(projectId, body, null, HttpStatusCode.Created, cancellationToken);
        return created.Id;
    }

    /// <summary>The ids of the steps the execution's pinned version carries, in their order.</summary>
    public async Task<IReadOnlyList<Guid>> StepIdsAsync(string token, Guid projectId, Guid runId, Guid executionId)
    {
        var execution = await api.Runs(token).ExecutionAsync(projectId, runId, executionId, HttpStatusCode.OK, cancellationToken);
        return execution.Steps.Select(step => step.StepId).ToList();
    }
}
