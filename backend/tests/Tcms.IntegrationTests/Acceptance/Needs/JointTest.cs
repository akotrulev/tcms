using System.Net;
using System.Text.RegularExpressions;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>
/// The base of Q2's tests: plan 041's <see cref="CutTest"/> with the test cases' three stacks and their open releases, <c>Backend 2.5.0</c>,
/// <c>Frontend 3.1.0</c> and <c>Mobile 1.4.0</c>. Each test files only the issues its needs join; a need is added through the API, after
/// both of its issues have a stack.
/// </summary>
public abstract class JointTest : CutTest
{
    protected StackIds Backend { get; private set; } = new(Guid.Empty, Guid.Empty);

    protected StackIds Frontend { get; private set; } = new(Guid.Empty, Guid.Empty);

    protected StackIds Mobile { get; private set; } = new(Guid.Empty, Guid.Empty);

    [SetUp]
    public async Task SeedTheStacksAsync()
    {
        Backend = await Flow.StackAsync("Backend", "2.5.0");
        Frontend = await Flow.StackAsync("Frontend", "3.1.0");
        Mobile = await Flow.StackAsync("Mobile", "1.4.0");
    }

    protected Task NeedAsync(string key, string needsKey) =>
        new JointNeedClient(Api, World.Member.Token).AddAsync(key, needsKey, Cancellation);

    /// <summary>A Task that carries the Backend stack and is in no release.</summary>
    protected async Task<string> UnreleasedAsync(string title)
    {
        var key = await FileAsync("Task", title);
        await Seed.PlaceIssueRowAsync(World.Company, key, Backend.Stack, null, null, Cancellation);
        return key;
    }

    /// <summary>A Task of the Backend stack, in no release, whose merged pull request waits for a second person.</summary>
    protected async Task<string> MergedAndWaitingAsync(string title)
    {
        var key = await UnreleasedAsync(title);
        await SqlAsync("UPDATE issue SET merge_waiting = 'NEEDS_SECOND_PERSON' WHERE issue_key = @key", ("key", key));
        return key;
    }

    /// <summary>The keys a preview of the release taken now shows.</summary>
    protected async Task<IReadOnlyList<string>> SeenAsync(StackIds of) =>
        Keys((await ManagerCuts.PreviewAsync(of.Release, Cancellation)).Contents);

    /// <summary>The releases of the project, each as <c>stack version status</c>, when no request has cut or made one.</summary>
    protected static string[] NothingCut =>
        ["Backend 2.5.0 OPEN", "Frontend 3.1.0 OPEN", "Main 1.0.0 OPEN", "Mobile 1.4.0 OPEN"];

    /// <summary>The project's <c>release.cut</c> audit rows.</summary>
    protected Task<IReadOnlyList<AuditRow>> CutRecordsAsync() => Access.AuditRowsAsync(World.Company, "release.cut", Cancellation);

    /// <summary>The issue keys <c>cutWithoutNeeds</c> holds in the audit row of this release's cut; none when the row has no such member.</summary>
    protected async Task<IReadOnlyList<string>> CutWithoutAsync(StackIds of)
    {
        var record = (await CutRecordsAsync()).Single(row => row.TargetIds.Contains(of.Release));
        return Regex.Matches(record.Changes.GetValueOrDefault("cutWithoutNeeds", string.Empty), @"STK-\d+")
            .Select(match => match.Value)
            .ToList();
    }

    /// <summary>A refusal of that status and type whose <c>detail</c> holds every one of <paramref name="named"/>.</summary>
    protected static void AssertRefusal(RestResponse response, HttpStatusCode status, string type, params string[] named)
    {
        AssertProblem(response, status, type);
        var detail = ApiClient.Deserialize<Problem>(response).Detail;
        foreach (var name in named)
        {
            Assert.That(detail, Does.Contain(name), response.Content);
        }
    }

    protected static (string Key, string NeedsKey)[] Pairs(CutPreview preview) =>
        preview.Needs.Select(need => (need.Issue.Key, need.Needs.Key)).ToArray();
}
