using System.Globalization;
using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Integration.GitHub;

/// <summary>
/// The fields of a <c>pull_request</c> delivery the receiver reads (plan 038 spec, "Data crossing the boundary"), and nothing else.
/// A body without one of them is no pull request the product can follow: <see cref="TryRead"/> is false and the answer is <c>400</c>.
/// <c>head.repo</c> may be null or absent — GitHub drops it when a fork is deleted — which reads as a fork.
/// </summary>
internal sealed record PullRequestPayload(
    int Number,
    string Url,
    string Title,
    string? Description,
    string HeadBranch,
    string BaseBranch,
    string AuthorLogin,
    bool Draft,
    bool Merged,
    bool Closed,
    bool FromFork,
    DateTimeOffset UpdatedAt,
    string RepositoryFullName)
{
    public const int MaxUrl = 2000;

    public const int MaxTitle = 500;

    /// <summary>The state as the product keeps it: merged beats closed beats draft.</summary>
    public PullRequestState State => Merged ? PullRequestState.MERGED
        : Closed ? PullRequestState.CLOSED
        : Draft ? PullRequestState.DRAFT
        : PullRequestState.OPEN;

    /// <summary>The title as stored: at most <see cref="MaxTitle"/> characters, never half of a surrogate pair.</summary>
    public string StoredTitle => Title.Length <= MaxTitle ? Title
        : char.IsHighSurrogate(Title[MaxTitle - 1]) ? Title[..(MaxTitle - 1)]
        : Title[..MaxTitle];

    /// <summary>An absolute <c>http</c> or <c>https</c> address: the link is shown to people as a link, so no other scheme is stored.</summary>
    private static bool IsWebAddress(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address) && address.Scheme is "http" or "https";

    public static bool TryRead(JsonElement root, string action, out PullRequestPayload? payload)
    {
        payload = null;
        if (Member(root, "pull_request") is not { ValueKind: JsonValueKind.Object } pull
            || Member(root, "repository") is not { ValueKind: JsonValueKind.Object } repository
            || Member(pull, "base") is not { ValueKind: JsonValueKind.Object } baseSide
            || Member(pull, "head") is not { ValueKind: JsonValueKind.Object } headSide
            || Member(pull, "user") is not { ValueKind: JsonValueKind.Object } user
            || Member(root, "number") is not { ValueKind: JsonValueKind.Number } number
            || !number.TryGetInt32(out var numberValue)
            || Text(pull, "html_url") is not { Length: > 0 and <= MaxUrl } url
            || !IsWebAddress(url)
            || Text(pull, "title") is not { } title
            || Text(baseSide, "ref") is not { } baseBranch
            || Text(headSide, "ref") is not { } headBranch
            || Text(user, "login") is not { } login
            || Text(repository, "full_name") is not { Length: > 0 } fullName
            || Member(baseSide, "repo") is not { ValueKind: JsonValueKind.Object } baseRepo
            || Text(baseRepo, "full_name") is not { Length: > 0 } baseName
            || Flag(pull, "draft") is not { } draft
            || Flag(pull, "merged") is not { } merged
            || Text(pull, "updated_at") is not { } stamp
            || !DateTimeOffset.TryParse(
                stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var updatedAt))
        {
            return false;
        }

        var closed = action == "closed" || Text(pull, "state") == "closed";
        var headName = Member(headSide, "repo") is { ValueKind: JsonValueKind.Object } headRepo ? Text(headRepo, "full_name") : null;
        payload = new PullRequestPayload(
            numberValue,
            url,
            title,
            Text(pull, "body"),
            headBranch,
            baseBranch,
            login,
            draft,
            merged,
            closed || merged,
            !string.Equals(headName, baseName, StringComparison.OrdinalIgnoreCase),
            updatedAt,
            fullName);
        return true;
    }

    /// <summary>The member <paramref name="name"/> of <paramref name="parent"/>, or null when it is absent.</summary>
    internal static JsonElement? Member(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var member) ? member : null;

    /// <summary>The string member <paramref name="name"/>, or null when it is absent, null or not a string.</summary>
    internal static string? Text(JsonElement parent, string name) =>
        Member(parent, name) is { ValueKind: JsonValueKind.String } member ? member.GetString() : null;

    private static bool? Flag(JsonElement parent, string name) => Member(parent, name) switch
    {
        { ValueKind: JsonValueKind.True } => true,
        { ValueKind: JsonValueKind.False } => false,
        _ => null,
    };
}
