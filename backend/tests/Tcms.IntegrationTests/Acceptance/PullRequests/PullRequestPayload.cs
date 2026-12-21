using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>The instants of TD2's SEND recipe: <c>T&lt;k&gt;</c> is <c>2026-12-21T09:&lt;kk&gt;:00Z</c>.</summary>
public static class Stamp
{
    public static DateTimeOffset At(int minute) => new(2026, 12, 21, 9, minute, 0, TimeSpan.Zero);
}

/// <summary>
/// A GitHub <c>pull_request</c> delivery's body, member by member as TD2's SEND recipe writes it: only the fields the spec says the receiver reads.
/// <see cref="Without"/> leaves one out by its dotted path; <see cref="ToJson"/> is the one serialization a test signs and sends.
/// </summary>
public sealed record PullRequestPayload(string Action, int Number, string Repository, DateTimeOffset UpdatedAt)
{
    public string Title { get; init; } = "Change";

    public string? Description { get; init; }

    public string Head { get; init; } = "work";

    public string Base { get; init; } = "main";

    public string? HeadRepository { get; init; }

    public bool HeadRepositoryDeleted { get; init; }

    public bool Draft { get; init; }

    public bool Merged { get; init; }

    public string Author { get; init; } = "milo-gh";

    public string? Url { get; init; }

    public string? DefaultBranchSaid { get; init; }

    public IReadOnlyList<string> Omitted { get; init; } = [];

    /// <summary>The pull request's address as GitHub would give it, unless a test set <see cref="Url"/>.</summary>
    public string Address => Url ?? $"https://github.com/{Repository}/pull/{Number.ToString(CultureInfo.InvariantCulture)}";

    public PullRequestPayload Without(string path) => this with { Omitted = [.. Omitted, path] };

    /// <summary>The same pull request with its description padded so the whole body is exactly <paramref name="totalBytes"/> bytes.</summary>
    public PullRequestPayload PaddedTo(int totalBytes)
    {
        var bare = this with { Description = "x" };
        var padding = totalBytes - Encoding.UTF8.GetByteCount(bare.ToJson()) + 1;
        return this with { Description = new string('a', padding) };
    }

    public string ToJson()
    {
        var repository = new JsonObject { ["full_name"] = Repository };
        if (DefaultBranchSaid is not null)
        {
            repository["default_branch"] = DefaultBranchSaid;
        }

        var root = new JsonObject
        {
            ["action"] = Action,
            ["number"] = Number,
            ["pull_request"] = new JsonObject
            {
                ["html_url"] = Address,
                ["title"] = Title,
                ["body"] = Description,
                ["state"] = Action == "closed" ? "closed" : "open",
                ["draft"] = Draft,
                ["merged"] = Merged,
                ["updated_at"] = UpdatedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                ["user"] = new JsonObject { ["login"] = Author },
                ["head"] = new JsonObject
                {
                    ["ref"] = Head,
                    ["repo"] = HeadRepositoryDeleted ? null : new JsonObject { ["full_name"] = HeadRepository ?? Repository },
                },
                ["base"] = new JsonObject { ["ref"] = Base, ["repo"] = new JsonObject { ["full_name"] = Repository } },
            },
            ["repository"] = repository,
        };
        foreach (var path in Omitted)
        {
            Remove(root, path.Split('.'));
        }

        return root.ToJsonString();
    }

    private static void Remove(JsonObject node, string[] path)
    {
        var parent = path.Take(path.Length - 1).Aggregate(node, (current, step) => (JsonObject)current[step]!);
        parent.Remove(path[^1]);
    }
}
