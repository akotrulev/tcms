using System.Net;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the suite composition tests do to a project as a person would (plan 027 Q1): create suites and cases, claim, tag,
/// refile, rename, retitle, move in bulk and move a suite along its ladder — each asserting the status it needs to go on, so a
/// test never reads a composition it failed to arrange.
/// </summary>
public sealed class CompositionFlow(ApiClient api, Guid projectId, string token, CancellationToken cancellationToken)
{
    public async Task<Guid> CreateSuiteAsync(string name, params Guid[] caseIds)
    {
        var input = caseIds.Length == 0 ? SuiteInputs.Named(name) : SuiteInputs.Claiming(name, caseIds);
        return (await api.Suites(token).CreateAsync(projectId, input, null, HttpStatusCode.Created, cancellationToken)).Id;
    }

    public async Task<Guid> CreateCaseAsync(string title, Guid? suiteId) =>
        (await api.Cases(token).CreateAsync(projectId, CaseInputs.Titled(title, suiteId), HttpStatusCode.Created, cancellationToken)).Id;

    public async Task ClaimAsync(Guid suiteId, params Guid[] caseIds) =>
        await api.Suites(token).UpdateAsync(
            projectId, suiteId, SuiteInputs.Claiming(await NameOfAsync(suiteId), caseIds), null, HttpStatusCode.OK, cancellationToken);

    public async Task TagRuleAsync(Guid suiteId, string tag) =>
        await api.Suites(token).UpdateAsync(
            projectId, suiteId, SuiteInputs.Ruled(await NameOfAsync(suiteId), tag), null, HttpStatusCode.OK, cancellationToken);

    public async Task RenameAsync(Guid suiteId, string name) =>
        await api.Suites(token).UpdateAsync(projectId, suiteId, SuiteInputs.Named(name), null, HttpStatusCode.OK, cancellationToken);

    public async Task MoveSuiteAsync(string actorToken, Guid suiteId, LifecycleStatus status) =>
        await api.Suites(actorToken).SetStatusAsync(projectId, suiteId, new SuiteStatusInput(status), HttpStatusCode.OK, cancellationToken);

    public async Task RetitleAsync(Guid caseId, string title) =>
        await api.Cases(token).UpdateAsync(
            projectId, caseId, CaseInputs.Edit(await StoredAsync(caseId)) with { Title = title }, HttpStatusCode.OK, cancellationToken);

    public async Task RefileAsync(Guid caseId, Guid suiteId) =>
        await api.Cases(token).UpdateAsync(
            projectId, caseId, CaseInputs.Edit(await StoredAsync(caseId)) with { SuiteId = suiteId }, HttpStatusCode.OK, cancellationToken);

    public async Task RetagAsync(Guid caseId, params string[] tags) =>
        await api.Cases(token).UpdateAsync(
            projectId, caseId, CaseInputs.Edit(await StoredAsync(caseId)) with { Tags = tags }, HttpStatusCode.OK, cancellationToken);

    public async Task DeleteCaseAsync(Guid caseId) =>
        await api.Cases(token).DeleteAsync(projectId, caseId, HttpStatusCode.NoContent, cancellationToken);

    public async Task MoveCasesToSuiteAsync(Guid suiteId, bool dryRun, params Guid[] caseIds) =>
        await api.Cases(token).BulkAsync(
            projectId,
            new BulkOperation(BulkOperationAction.MOVE_TO_SUITE, caseIds, dryRun, new BulkPayload(null, null, null, null, null, null, suiteId, null)),
            HttpStatusCode.OK,
            cancellationToken);

    private async Task<string> NameOfAsync(Guid suiteId) =>
        (await api.Suites(token).GetAsync(projectId, suiteId, HttpStatusCode.OK, cancellationToken)).Name;

    private Task<TestCase> StoredAsync(Guid caseId) => api.Cases(token).GetAsync(projectId, caseId, HttpStatusCode.OK, cancellationToken);
}
