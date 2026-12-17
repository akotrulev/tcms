using ReviewView = Tcms.Http.Contract.Review;

namespace Tcms.Project;

/// <summary>What a review write came to — the Java <c>ReviewService.Outcome</c>.</summary>
internal abstract record ReviewWrite
{
    private ReviewWrite()
    {
    }

    /// <summary>The project is unreachable, or an id in the path names nothing in it: one bodiless 404 (§6t).</summary>
    public sealed record NotFound : ReviewWrite;

    /// <summary>The review is visible and the key this write costs is not held.</summary>
    public sealed record Forbidden : ReviewWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ReviewWrite;

    /// <summary>The review has already ended: 409, since nothing about the request is malformed.</summary>
    public sealed record Closed(string Message) : ReviewWrite;

    /// <summary>Written (or already so): the whole review, so the caller re-renders the trail.</summary>
    public sealed record Recorded(ReviewView View) : ReviewWrite;
}
