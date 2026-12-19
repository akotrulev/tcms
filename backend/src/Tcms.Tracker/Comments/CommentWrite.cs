using IssueCommentView = Tcms.Http.Contract.IssueComment;

namespace Tcms.Tracker.Comments;

/// <summary>What adding a comment did — the Java <c>CommentService.Outcome</c>.</summary>
internal abstract record CommentWrite
{
    private CommentWrite()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : CommentWrite;

    public sealed record Created(IssueCommentView View) : CommentWrite;
}
