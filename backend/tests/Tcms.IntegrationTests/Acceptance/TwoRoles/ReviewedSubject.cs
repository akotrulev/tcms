using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// One kind of thing AC16 lets a person approve: how one is submitted, approved and read back. The rows of the two
/// self-approval tests.
/// </summary>
public sealed record ReviewedSubject(
    string Kind,
    Func<AlphaContent, Person, Task<Guid>> SubmitAsync,
    Func<ApiClient, string, Guid, Guid, CancellationToken, Task<RestResponse>> ApproveAsync,
    Func<ApiClient, string, Guid, Guid, CancellationToken, Task<string>> StandingAsync)
{
    public static readonly ReviewedSubject[] All =
    [
        new(
            "case",
            (content, submitter) => content.SubmittedCaseAsync(submitter),
            (api, session, project, id, cancellationToken) =>
                api.Cases(session).SetStatusRawAsync(project, id, BulkBodies.Status("APPROVED"), cancellationToken),
            async (api, session, project, id, cancellationToken) =>
                (await api.Cases(session).GetAsync(project, id, HttpStatusCode.OK, cancellationToken)).LifecycleStatus.ToString()),
        new(
            "suite",
            (content, submitter) => content.SubmittedSuiteAsync(submitter),
            (api, session, project, id, cancellationToken) =>
                api.Suites(session).SetStatusRawAsync(project, id, "APPROVED", cancellationToken),
            async (api, session, project, id, cancellationToken) =>
                (await api.Suites(session).GetAsync(project, id, HttpStatusCode.OK, cancellationToken)).LifecycleStatus.ToString()),
        new(
            "plan",
            (content, submitter) => content.SubmittedPlanAsync(submitter),
            (api, session, project, id, cancellationToken) =>
                api.Plans(session).SetStatusRawAsync(project, id, new PlanStatusInput(PlanStatusInputStatus.APPROVED), cancellationToken),
            async (api, session, project, id, cancellationToken) =>
                (await api.Plans(session).GetAsync(project, id, cancellationToken)).Status.ToString()),
    ];

    public override string ToString() => Kind;
}
