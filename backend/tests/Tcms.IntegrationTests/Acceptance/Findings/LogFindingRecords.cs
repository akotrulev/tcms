using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>TD2's findings as recorded, in the order that numbers them 1 to 4.</summary>
public sealed record LogFindingFour(Finding F1, Finding F2, Finding F3, Finding F4);

/// <summary>A status and, for a refusal, the problem's type.</summary>
public sealed record LogFindingAnswer(HttpStatusCode Status, string? Type)
{
    public static LogFindingAnswer NotOpen { get; } = new(HttpStatusCode.UnprocessableEntity, "finding-not-open");

    public static LogFindingAnswer Of(RestResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var type = (int)response.StatusCode >= 400 && response.Content is { Length: > 0 }
            ? ApiClient.Deserialize<Problem>(response).Type
            : null;
        return new LogFindingAnswer(response.StatusCode, type);
    }
}

/// <summary>Everything a refused request could have changed, as it reads now: equal before and after means nothing was written.</summary>
public sealed record LogFindingState(string Findings, long Issues, string Comments, long Checks, int Audits);

/// <summary>The members of a new bug the report decides.</summary>
public sealed record LogFindingBugShape(
    string Type,
    string Title,
    Priority? Priority,
    Guid? StackId,
    Guid? AreaId,
    string? ParentKey,
    bool Assigned,
    bool Released,
    bool MustTest)
{
    public static LogFindingBugShape Of(Issue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return new LogFindingBugShape(
            issue.Type.Name,
            issue.Title,
            issue.Priority,
            issue.StackId,
            issue.Area?.Id,
            issue.ParentKey,
            issue.Assignee is not null,
            issue.Release is not null,
            issue.MustTest);
    }
}

/// <summary>Whether a finding reads as one that may be returned, and what returning it answered.</summary>
public sealed record LogFindingReturn(bool Returnable, HttpStatusCode Status, string? Type);

/// <summary>What the log, the close and the reopen answered one caller.</summary>
public sealed record LogFindingDecisions(LogFindingAnswer Close, LogFindingAnswer Reopen);
