using System.Globalization;
using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// What a test stands on and reads back: filings and rejections as the people of a <see cref="FilingWorld"/>, and the issue states
/// (done, frozen in a cut or closed release) reached through the API. Nothing here accepts or asks for a proposal.
/// </summary>
public sealed class FilingFlow(ApiClient api, FilingWorld world, CancellationToken cancellationToken)
{
    public StackActor Actor(string name) => name switch
    {
        "Mara" => world.Mara,
        "Milo" => world.Milo,
        "MiloAssistant" => world.MiloAssistant,
        "Ci" => world.Ci,
        "Zed" => world.Zed,
        "Pia" => world.Pia,
        "PiaAssistant" => world.PiaAssistant,
        "Uma" => world.Uma,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such actor in the world."),
    };

    public FilingClient As(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new FilingClient(api, actor.Token);
    }

    public FilingClient Milo => As(world.Milo);

    /// <summary>TD2's R-F1: Milo's assistant files F1 on <c>PAY-2</c>.</summary>
    public Task<RefinementOutcome> FileStandardAsync() =>
        As(world.MiloAssistant).FileAsync("PAY-2", FilingBodies.Standard(), cancellationToken);

    public async Task<IReadOnlyList<RefinementItem>> WaitingAsync(string key) =>
        (await Milo.ReadAsync(key, cancellationToken)).Waiting;

    public async Task<IReadOnlyList<Guid>> IdsAsync(string key, params string[] titles)
    {
        var waiting = await WaitingAsync(key);
        return titles.Select(title => waiting.Single(item => item.Title == title).Id).ToList();
    }

    public async Task<Tcms.Http.Contract.Refinement> RejectAsync(string key, params string[] titles) =>
        await Milo.RejectAsync(key, await IdsAsync(key, titles), cancellationToken);

    /// <summary>A request to reject round 1's third criterion after a second round replaced it, alone or with the item that waits.</summary>
    public async Task<IReadOnlyList<Guid>> SupersededIdsAsync(bool withTheWaitingOne)
    {
        await FileStandardAsync();
        var superseded = await IdsAsync("PAY-2", "The upload shows how many rows were imported");
        await Milo.FileAsync("PAY-2", FilingBodies.Criteria("Uploads are logged"), cancellationToken);
        return withTheWaitingOne ? [.. superseded, .. await IdsAsync("PAY-2", "Uploads are logged")] : superseded;
    }

    /// <summary>An item that is not <c>PAY-2</c>'s: one waiting on <c>PAY-4</c>, or one on a story of <c>OPS</c>.</summary>
    public async Task<Guid> ForeignItemAsync(string source)
    {
        var (actor, key) = source switch
        {
            "PAY-4" => (world.Milo, "PAY-4"),
            "OPS" => (world.Pia, await StoryInOperationsAsync()),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, "No such source."),
        };
        await As(actor).FileAsync(key, FilingBodies.Criteria("Totals match"), cancellationToken);
        return (await As(actor).ReadAsync(key, cancellationToken)).Waiting.Single().Id;
    }

    public async Task<IReadOnlyList<string>> CriteriaAsync(string key)
    {
        var issue = await api.Issues(world.Mara.Token).GetAsync(key, cancellationToken);
        return (issue.AcceptanceCriteria ?? [])
            .OrderBy(criterion => criterion.Position)
            .Select(criterion => $"{(criterion.Done ? "[x]" : "[ ]")} {criterion.Text}")
            .ToList();
    }

    public async Task<IReadOnlyList<string>> ProjectIssueKeysAsync() =>
        (await api.Issues(world.Mara.Token).ListAsync(world.Project, cancellationToken)).Select(issue => issue.Key).ToList();

    public Task<IReadOnlyList<IssueSearchHit>> SearchAsync(string query) =>
        api.Issues(world.Milo.Token).SearchAsync(query, null, cancellationToken);

    /// <summary>Types the criteria into the story as an ordinary edit, the two it was seeded with first.</summary>
    public async Task AddCriterionByHandAsync(string key, string text)
    {
        var issues = api.Issues(world.Milo.Token);
        var issue = await issues.GetAsync(key, cancellationToken);
        var rows = (issue.AcceptanceCriteria ?? [])
            .OrderBy(criterion => criterion.Position)
            .Select(criterion => new CaseBody().With("text", criterion.Text).With("done", criterion.Done))
            .Append(new CaseBody().With("text", text).With("done", false))
            .ToList();
        await issues.UpdateAsync(key, new CaseBody().With("acceptanceCriteria", rows), cancellationToken);
    }

    public async Task<string> FileIssueAsync(string typeName, string title, string? parentKey = null, string? description = null)
    {
        var issues = api.Issues(world.Mara.Token);
        var body = IssueBodies.New(world.Project, await issues.TypeIdAsync(world.Project, typeName, cancellationToken), title);
        if (parentKey is not null)
        {
            body.With("parentKey", parentKey);
        }

        if (description is not null)
        {
            body.With("description", description);
        }

        return (await issues.CreateAsync(body, cancellationToken)).Key;
    }

    public async Task DeleteIssueAsync(string key)
    {
        var response = await api.Issues(world.Mara.Token).DeleteRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
    }

    public async Task MoveAsync(string key, string statusName)
    {
        var workflow = await api.Workflows(world.Mara.Token).GetAsync(world.Project, cancellationToken);
        await api.Issues(world.Mara.Token).TransitionAsync(
            key, workflow.Statuses.Single(status => status.Name == statusName).Id, cancellationToken);
    }

    /// <summary>TD2's stack sets: <c>K2</c> as seeded, <c>K1</c> without <c>Frontend</c>, <c>K0</c> with no active stack.</summary>
    public async Task UseStacksAsync(string set)
    {
        var archived = set switch
        {
            "K2" => Array.Empty<Guid>(),
            "K1" => [world.Frontend],
            "K0" => [world.Frontend, world.Backend],
            _ => throw new ArgumentOutOfRangeException(nameof(set), set, "No such stack set."),
        };
        foreach (var stack in archived)
        {
            await api.Stacks(world.Mara.Token).ArchiveAsync(stack, HttpStatusCode.OK, cancellationToken);
        }
    }

    /// <summary>Puts <c>PAY-2</c>, <c>PAY-3</c> or a new bug into the named state and answers the key of the subject.</summary>
    public async Task<string> SubjectAsync(string subject)
    {
        switch (subject)
        {
            case "done story":
                await MoveAsync("PAY-2", "Done");
                return "PAY-2";
            case "done story in a cut release":
                await CutWithAsync("PAY-2");
                return "PAY-2";
            case "story in a cut release":
                await FreezeAsync("PAY-2");
                return "PAY-2";
            case "story in a closed release":
                await CloseReleaseAroundAsync("PAY-2");
                return "PAY-2";
            case "sub-task":
                return "PAY-3";
            case "done sub-task":
                await MoveAsync("PAY-3", "Done");
                return "PAY-3";
            case "bug":
                return await FileIssueAsync("Bug", "Rounding is off");
            default:
                throw new ArgumentOutOfRangeException(nameof(subject), subject, "No such subject.");
        }
    }

    /// <summary>TD2's E-FROZEN: given <c>Backend</c>, finished, cut, then recorded Failed, so it is not done inside a cut release.</summary>
    public async Task FreezeAsync(string key)
    {
        var release = await CutWithAsync(key);
        await new VerdictClient(api, world.Mara.Token).RecordAsync(
            release, key, VerdictBodies.Failed("rounding off"), cancellationToken);
    }

    /// <summary>A passed story's release is taken to production and closed; the story is then moved back by hand.</summary>
    public async Task CloseReleaseAroundAsync(string key)
    {
        var release = await CutWithAsync(key);
        await new VerdictClient(api, world.Mara.Token).RecordAsync(release, key, VerdictBodies.Passed(), cancellationToken);
        var steps = new StepClient(api, world.Mara.Token);
        await steps.MarkAsync(release, StepBodies.Step([]), cancellationToken);
        await steps.SmokeAsync(release, StepBodies.Smoke("PASS"), cancellationToken);
        await steps.CloseAsync(release, StepBodies.Step([]), cancellationToken);
        await MoveAsync(key, "Refining");
    }

    /// <summary>One of the four operations this task's implementation serves, on <paramref name="key"/> as <paramref name="token"/>.</summary>
    public Task<RestResponse> SendAsync(string operation, string token, string key, Guid itemId)
    {
        var client = new FilingClient(api, token);
        return operation switch
        {
            "read" => client.ReadRawAsync(key, cancellationToken),
            "material" => client.MaterialRawAsync(key, cancellationToken),
            "file" => client.FileRawAsync(key, FilingBodies.Criteria("Planted from outside"), cancellationToken),
            "reject" => client.RejectRawAsync(key, [itemId], cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "No such operation."),
        };
    }

    /// <summary>
    /// 31 comments on <paramref name="key"/>, the second 2001 characters long, each a minute after the one before: the host's clock stands
    /// still, so the instants are spread by SQL.
    /// </summary>
    public async Task CommentThirtyOneTimesAsync(string key)
    {
        var issues = api.Issues(world.Milo.Token);
        for (var number = 1; number <= 31; number++)
        {
            var head = string.Create(CultureInfo.InvariantCulture, $"Comment {number:D2}");
            var comment = await issues.CommentAsync(
                key, number == 2 ? head + new string('x', 2001 - head.Length) : head, cancellationToken);
            await using var transaction = await CompanyTransaction.BeginAsync(
                SuiteSetup.Current.OwnerConnectionString, world.Company, cancellationToken);
            await transaction.ExecuteAsync(
                "UPDATE issue_comment SET created_at = created_at - make_interval(mins => @minutes) WHERE id = @id",
                cancellationToken,
                ("minutes", 31 - number),
                ("id", comment.Id));
            await transaction.CommitAsync(cancellationToken);
        }
    }

    /// <summary>Two filings on <c>PAY-2</c> sent while its row is held, released once both wait or have answered.</summary>
    public async Task<IReadOnlyList<RefinementOutcome>> FileTwiceAtOnceAsync()
    {
        var issueId = await new TrackerProbe(SuiteSetup.Current.OwnerConnectionString)
            .IssueIdAsync(world.Company, "PAY-2", cancellationToken);
        await using var held = await RunRowLock.HoldAsync(
            SuiteSetup.Current.OwnerConnectionString,
            world.Company,
            issueId,
            "SELECT id FROM issue WHERE id = @run FOR UPDATE",
            cancellationToken);
        var both = Task.WhenAll(
            Milo.FileAsync("PAY-2", FilingBodies.Criteria("Filed first"), cancellationToken),
            As(world.Mara).FileAsync("PAY-2", FilingBodies.Criteria("Filed second"), cancellationToken));
        await held.AwaitWaitersAsync(2, both, cancellationToken);
        await held.CommitAsync(cancellationToken);
        return await both;
    }

    private async Task<Guid> CutWithAsync(string key)
    {
        var issues = api.Issues(world.Mara.Token);
        await issues.UpdateAsync(key, new CaseBody().With("stackId", world.Backend), cancellationToken);
        await issues.IncludeAsync(key, cancellationToken);
        var stacks = await api.Stacks(world.Mara.Token).ListAsync(world.Project, false, cancellationToken);
        var release = stacks.Single(stack => stack.Id == world.Backend).OpenRelease!.Id;
        var cuts = new CutClient(api, world.Mara.Token);
        var preview = await cuts.PreviewAsync(release, cancellationToken);
        await cuts.CutAsync(
            release,
            CutBodies.Of(preview.Contents.Issues.Select(issue => issue.Key).ToArray(), [], null, null),
            cancellationToken);
        return release;
    }

    private async Task<string> StoryInOperationsAsync()
    {
        var issues = api.Issues(world.Pia.Token);
        var story = await issues.TypeIdAsync(world.OtherProject, "Story", cancellationToken);
        return (await issues.CreateAsync(IssueBodies.New(world.OtherProject, story, "Rotate the keys"), cancellationToken)).Key;
    }
}
