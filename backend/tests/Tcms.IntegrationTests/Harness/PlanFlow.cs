using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The arrangements the plan classes make through the real endpoints (plan 028 Q1), so a plan's shape and a case's version
/// row are never a fixture's opinion. Every step asserts the answer the test depends on, so a fixture that did not happen
/// fails as itself.
/// </summary>
public sealed class PlanFlow(ApiClient api, CancellationToken cancellationToken)
{
    /// <summary>A case titled <paramref name="title"/> filed in <paramref name="suiteId"/>, created through <c>POST /cases</c>.</summary>
    public async Task<Guid> CaseAsync(string token, Guid projectId, Guid suiteId, string title)
    {
        var created = await api.Cases(token).CreateJsonAsync(
            projectId, CaseBody.NewCase(title, suiteId), null, HttpStatusCode.Created, cancellationToken);
        return created.Id;
    }

    /// <summary>A plan with the two scope arms, created through <c>POST /plans</c>.</summary>
    public async Task<Guid> PlanAsync(
        string token, Guid projectId, string name, IReadOnlyList<Guid>? suiteIds = null, IReadOnlyList<Guid>? caseIds = null)
    {
        var body = PlanBodies.Named(name)
            .With("suiteIds", suiteIds ?? [])
            .With("caseIds", caseIds ?? []);
        var created = await api.Plans(token).CreateJsonAsync(projectId, body, null, HttpStatusCode.Created, cancellationToken);
        return created.Id;
    }

    /// <summary>Moves the plan to <paramref name="status"/>, which must answer 200.</summary>
    public Task<TestPlan> MoveAsync(string token, Guid projectId, Guid planId, PlanStatusInputStatus status) =>
        api.Plans(token).SetStatusAsync(projectId, planId, new PlanStatusInput(status), HttpStatusCode.OK, cancellationToken);

    /// <summary>The move with its answer unasserted, the status as text — for the tests whose subject is a refusal.</summary>
    public Task<RestResponse> AttemptMoveAsync(string token, Guid projectId, Guid planId, string status) =>
        api.Plans(token).SetStatusJsonRawAsync(projectId, planId, PlanBodies.Status(status), cancellationToken);

    /// <summary>A plan taken DRAFT, submitted, APPROVED.</summary>
    public async Task<Guid> ApprovedPlanAsync(string token, Guid projectId, string name)
    {
        var plan = await PlanAsync(token, projectId, name);
        await MoveAsync(token, projectId, plan, PlanStatusInputStatus.IN_REVIEW);
        await MoveAsync(token, projectId, plan, PlanStatusInputStatus.APPROVED);
        return plan;
    }

    /// <summary>A plan carrying every field a clone has to copy (<see cref="PlanBodies.Full"/>): created, then edited.</summary>
    public async Task<Guid> FullPlanAsync(string token, Guid projectId, Guid suiteId, Guid caseId, Guid sectionCaseId)
    {
        var plan = await PlanAsync(token, projectId, "Release 4.3");
        await api.Plans(token).UpdateJsonAsync(
            projectId, plan, PlanBodies.Full("Release 4.3", suiteId, caseId, sectionCaseId), null, HttpStatusCode.OK, cancellationToken);
        return plan;
    }
}
