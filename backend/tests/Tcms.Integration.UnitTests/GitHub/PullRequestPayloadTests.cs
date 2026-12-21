using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http.Contract;
using Tcms.Integration.GitHub;

namespace Tcms.Integration.UnitTests.GitHub;

/// <summary>The fields of a <c>pull_request</c> delivery the receiver reads, and what each missing one does.</summary>
[TestFixture]
public sealed class PullRequestPayloadTests
{
    private static JsonObject Delivery() => new()
    {
        ["action"] = "opened",
        ["number"] = 12,
        ["pull_request"] = new JsonObject
        {
            ["html_url"] = "https://github.com/acme/yard/pull/12",
            ["title"] = "ACME-1 change",
            ["body"] = "Closes ACME-2",
            ["state"] = "open",
            ["draft"] = false,
            ["merged"] = false,
            ["updated_at"] = "2026-12-21T09:05:00Z",
            ["user"] = new JsonObject { ["login"] = "milo-gh" },
            ["head"] = new JsonObject { ["ref"] = "work-12", ["repo"] = new JsonObject { ["full_name"] = "acme/yard" } },
            ["base"] = new JsonObject { ["ref"] = "main", ["repo"] = new JsonObject { ["full_name"] = "acme/yard" } },
        },
        ["repository"] = new JsonObject { ["full_name"] = "acme/yard" },
    };

    private static PullRequestPayload? Read(JsonObject delivery, string action = "opened")
    {
        using var document = JsonDocument.Parse(delivery.ToJsonString());
        return PullRequestPayload.TryRead(document.RootElement, action, out var payload) ? payload : null;
    }

    private static JsonObject Pull(JsonObject delivery) => (JsonObject)delivery["pull_request"]!;

    [Test]
    public void Should_ReadEveryField_When_TheDeliveryIsWhole()
    {
        var payload = Read(Delivery());

        Assert.That(payload, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(payload!.Number, Is.EqualTo(12));
            Assert.That(payload.Url, Is.EqualTo("https://github.com/acme/yard/pull/12"));
            Assert.That(payload.Title, Is.EqualTo("ACME-1 change"));
            Assert.That(payload.Description, Is.EqualTo("Closes ACME-2"));
            Assert.That(payload.HeadBranch, Is.EqualTo("work-12"));
            Assert.That(payload.BaseBranch, Is.EqualTo("main"));
            Assert.That(payload.AuthorLogin, Is.EqualTo("milo-gh"));
            Assert.That(payload.RepositoryFullName, Is.EqualTo("acme/yard"));
            Assert.That(payload.UpdatedAt, Is.EqualTo(new DateTimeOffset(2026, 12, 21, 9, 5, 0, TimeSpan.Zero)));
            Assert.That(payload.FromFork, Is.False);
            Assert.That(payload.State, Is.EqualTo(PullRequestState.OPEN));
        });
    }

    [TestCase("javascript:alert(1)")]
    [TestCase("data:text/html,x")]
    [TestCase("github.com/acme/yard/pull/12")]
    [TestCase("ftp://github.com/acme/yard/pull/12")]
    public void Should_RefuseTheDelivery_When_TheLinkIsNotAnAbsoluteWebAddress(string address)
    {
        var delivery = Delivery();
        Pull(delivery)["html_url"] = address;

        Assert.That(Read(delivery), Is.Null);
    }

    [Test]
    public void Should_ReadTheDelivery_When_TheLinkIsPlainHttp()
    {
        var delivery = Delivery();
        Pull(delivery)["html_url"] = "http://ghe.example/acme/yard/pull/12";

        Assert.That(Read(delivery)!.Url, Is.EqualTo("http://ghe.example/acme/yard/pull/12"));
    }

    [TestCase("action", true)]
    [TestCase("number", false)]
    [TestCase("pull_request", false)]
    [TestCase("pull_request.html_url", false)]
    [TestCase("pull_request.title", false)]
    [TestCase("pull_request.base", false)]
    [TestCase("pull_request.base.ref", false)]
    [TestCase("pull_request.base.repo", false)]
    [TestCase("pull_request.head", false)]
    [TestCase("pull_request.head.ref", false)]
    [TestCase("pull_request.user", false)]
    [TestCase("pull_request.user.login", false)]
    [TestCase("pull_request.draft", false)]
    [TestCase("pull_request.merged", false)]
    [TestCase("pull_request.updated_at", false)]
    [TestCase("repository", false)]
    [TestCase("repository.full_name", false)]
    public void Should_RefuseTheDelivery_When_AFieldIsMissing(string missing, bool readsWithout)
    {
        var delivery = Delivery();
        var path = missing.Split('.');
        var parent = path.Take(path.Length - 1).Aggregate(delivery, (node, step) => (JsonObject)node[step]!);
        parent.Remove(path[^1]);

        Assert.That(Read(delivery) is not null, Is.EqualTo(readsWithout), missing);
    }

    [TestCase("pull_request.title", 5)]
    [TestCase("pull_request.html_url", null)]
    [TestCase("pull_request.draft", "false")]
    [TestCase("pull_request.merged", "yes")]
    [TestCase("pull_request.updated_at", "not a date")]
    [TestCase("pull_request.updated_at", 7)]
    [TestCase("pull_request.user.login", null)]
    [TestCase("repository.full_name", "")]
    [TestCase("pull_request.html_url", "")]
    public void Should_RefuseTheDelivery_When_AFieldHasTheWrongKindOrIsEmpty(string at, object? replacement)
    {
        var delivery = Delivery();
        var path = at.Split('.');
        var parent = path.Take(path.Length - 1).Aggregate(delivery, (node, step) => (JsonObject)node[step]!);
        parent[path[^1]] = replacement is null ? null : JsonValue.Create(replacement);

        Assert.That(Read(delivery), Is.Null, at);
    }

    [Test]
    public void Should_RefuseTheDelivery_When_TheNumberIsNotAnInteger()
    {
        var delivery = Delivery();
        delivery["number"] = 1.5;

        Assert.That(Read(delivery), Is.Null);
    }

    [TestCase(2000, true)]
    [TestCase(2001, false)]
    public void Should_BoundTheAddress_At2000Characters(int length, bool read)
    {
        var delivery = Delivery();
        Pull(delivery)["html_url"] = "https://github.com/" + new string('a', length - "https://github.com/".Length);

        Assert.That(Read(delivery) is not null, Is.EqualTo(read), $"{length} characters");
    }

    [Test]
    public void Should_ReadAnAbsentOrNullDescription_As_None()
    {
        var delivery = Delivery();
        Pull(delivery)["body"] = null;
        var absent = Delivery();
        Pull(absent).Remove("body");

        Assert.Multiple(() =>
        {
            Assert.That(Read(delivery)!.Description, Is.Null);
            Assert.That(Read(absent)!.Description, Is.Null);
        });
    }

    [Test]
    public void Should_ReadAFork_When_TheHeadRepositoryDiffers()
    {
        var delivery = Delivery();
        ((JsonObject)Pull(delivery)["head"]!)["repo"] = new JsonObject { ["full_name"] = "stranger/yard" };

        Assert.That(Read(delivery)!.FromFork, Is.True);
    }

    [Test]
    public void Should_ReadAFork_When_TheHeadRepositoryWasDeleted()
    {
        var nulled = Delivery();
        ((JsonObject)Pull(nulled)["head"]!)["repo"] = null;
        var absent = Delivery();
        ((JsonObject)Pull(absent)["head"]!).Remove("repo");

        Assert.Multiple(() =>
        {
            Assert.That(Read(nulled)!.FromFork, Is.True, "null");
            Assert.That(Read(absent)!.FromFork, Is.True, "absent");
        });
    }

    [Test]
    public void Should_NotReadAFork_When_TheHeadRepositoryDiffersOnlyByCase()
    {
        var delivery = Delivery();
        ((JsonObject)Pull(delivery)["head"]!)["repo"] = new JsonObject { ["full_name"] = "Acme/Yard" };

        Assert.That(Read(delivery)!.FromFork, Is.False);
    }

    [TestCase("opened", false, false, "open", PullRequestState.OPEN)]
    [TestCase("opened", true, false, "open", PullRequestState.DRAFT)]
    [TestCase("converted_to_draft", true, false, "open", PullRequestState.DRAFT)]
    [TestCase("ready_for_review", false, false, "open", PullRequestState.OPEN)]
    [TestCase("reopened", false, false, "open", PullRequestState.OPEN)]
    [TestCase("closed", false, false, "closed", PullRequestState.CLOSED)]
    [TestCase("closed", true, false, "closed", PullRequestState.CLOSED)]
    [TestCase("closed", false, true, "closed", PullRequestState.MERGED)]
    [TestCase("edited", false, false, "closed", PullRequestState.CLOSED)]
    [TestCase("edited", false, true, "closed", PullRequestState.MERGED)]
    [TestCase("edited", true, false, "open", PullRequestState.DRAFT)]
    public void Should_ReadTheState_FromTheActionDraftMergedAndState(string action, bool draft, bool merged, string state, PullRequestState expected)
    {
        var delivery = Delivery();
        delivery["action"] = action;
        var pull = Pull(delivery);
        pull["draft"] = draft;
        pull["merged"] = merged;
        pull["state"] = state;

        Assert.That(Read(delivery, action)!.State, Is.EqualTo(expected));
    }

    [Test]
    public void Should_ReadAClosedPullRequest_When_TheActionIsClosedAndStateIsAbsent()
    {
        var delivery = Delivery();
        Pull(delivery).Remove("state");

        Assert.That(Read(delivery, "closed")!.State, Is.EqualTo(PullRequestState.CLOSED));
    }

    [TestCase(499, 499)]
    [TestCase(500, 500)]
    [TestCase(501, 500)]
    public void Should_CutTheTitleTo500Characters(int length, int stored)
    {
        var delivery = Delivery();
        Pull(delivery)["title"] = new string('t', length);

        Assert.That(Read(delivery)!.StoredTitle, Has.Length.EqualTo(stored));
    }

    [Test]
    public void Should_NotSplitASurrogatePair_When_TheCutFallsInsideOne()
    {
        var delivery = Delivery();
        Pull(delivery)["title"] = new string('t', 499) + "😀" + "tail";

        var stored = Read(delivery)!.StoredTitle;

        Assert.Multiple(() =>
        {
            Assert.That(stored, Has.Length.EqualTo(499));
            Assert.That(stored, Is.EqualTo(new string('t', 499)));
        });
    }

    [Test]
    public void Should_KeepAWholePairAtTheEdge_When_TheCutFallsAfterOne()
    {
        var delivery = Delivery();
        Pull(delivery)["title"] = new string('t', 498) + "😀" + "tail";

        Assert.That(Read(delivery)!.StoredTitle, Has.Length.EqualTo(500));
    }

    [Test]
    public void Should_ReadAnAbsentMemberAsNull_And_ANonObjectParentAsAbsent()
    {
        using var document = JsonDocument.Parse("""{"a":"x","b":1}""");

        Assert.Multiple(() =>
        {
            Assert.That(PullRequestPayload.Text(document.RootElement, "a"), Is.EqualTo("x"));
            Assert.That(PullRequestPayload.Text(document.RootElement, "b"), Is.Null, "not a string");
            Assert.That(PullRequestPayload.Text(document.RootElement, "c"), Is.Null, "absent");
            Assert.That(PullRequestPayload.Member(document.RootElement.GetProperty("a"), "x"), Is.Null, "a string has no members");
        });
    }
}
