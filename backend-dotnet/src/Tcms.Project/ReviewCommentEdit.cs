using CommentEntity = Tcms.Project.Persistence.ReviewComment;

namespace Tcms.Project;

/// <summary>
/// A review comment, validated — the Java <c>ReviewCommentEdit</c>. The body is required, trimmed and under
/// <see cref="MaxBody"/>; a reply names a root of the same review, so a thread is exactly one level deep.
/// </summary>
internal sealed record ReviewCommentEdit(string Body, Guid? ParentId)
{
    public const int MaxBody = 5_000;

    /// <param name="parent">The parent the request named, resolved through the review; null when none was named and when the
    /// named one did not resolve — the request tells the two apart.</param>
    public static Outcome Validate(ReviewCommentBody? request, CommentEntity? parent)
    {
        var errors = new FieldErrors();
        var body = request?.Body?.Trim();
        if (string.IsNullOrEmpty(body))
        {
            errors.Add("body", "Write a comment.");
        }
        else if (body.Length > MaxBody)
        {
            errors.Add("body", $"Keep the comment under {MaxBody} characters.");
        }

        if (request?.ParentId is not null && parent is not { IsRoot: true })
        {
            errors.Add("parentId", "That comment cannot be replied to.");
        }

        return errors.IsEmpty && body is not null
            ? new Outcome.Valid(new ReviewCommentEdit(body, request?.ParentId))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    internal abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        public sealed record Valid(ReviewCommentEdit Edit) : Outcome;
    }
}
