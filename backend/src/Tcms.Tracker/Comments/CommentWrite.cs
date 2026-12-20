using IssueCommentView = Tcms.Http.Contract.IssueComment;

namespace Tcms.Tracker.Comments;

/// <summary>What adding, editing or deleting a comment did.</summary>
internal abstract record CommentWrite
{
    private CommentWrite()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : CommentWrite;

    public sealed record Created(IssueCommentView View) : CommentWrite;

    public sealed record Updated(IssueCommentView View) : CommentWrite;

    public sealed record Deleted : CommentWrite;

    /// <summary>The id is no comment of this issue.</summary>
    public sealed record Missing : CommentWrite;

    public sealed record NotTheAuthor : CommentWrite;

    public sealed record MayNotDelete : CommentWrite;
}
