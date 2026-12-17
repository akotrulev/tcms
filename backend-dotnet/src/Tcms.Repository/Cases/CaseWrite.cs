using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>
/// What a case write did — the Java <c>CaseCreateService</c>, <c>CaseUpdateService</c>, <c>CaseDeleteService</c> and
/// <c>CaseStatusService</c> outcomes in one sealed family, so every endpoint's mapping is exhaustive and a sixth shape added later cannot
/// be quietly defaulted.
/// </summary>
internal abstract record CaseWrite
{
    private CaseWrite()
    {
    }

    /// <summary>Unreachable project, or no live case in it: one bodiless 404 for both (§6t).</summary>
    public sealed record NotFound : CaseWrite;

    /// <summary>Readable, and the permission this action needs is not held.</summary>
    public sealed record Forbidden : CaseWrite;

    /// <summary>A delete by a caller whose permission is <c>OWN</c>-qualified and who did not create the case.</summary>
    public sealed record NotTheAuthor : CaseWrite;

    /// <summary>Field name to messages, for the form to land on its inputs.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : CaseWrite;

    /// <summary>The client's <c>If-Match</c> did not match the stored <c>lockVersion</c>, or a write raced this one.</summary>
    public sealed record Stale : CaseWrite;

    /// <summary>A status move the case's state or the project's review policy refuses (409).</summary>
    public sealed record Refused(string Message) : CaseWrite;

    /// <summary>A new case (201).</summary>
    public sealed record Created(TestCase View) : CaseWrite;

    /// <summary>A retry of a create that already succeeded (200, no <c>Location</c>), so "I made this" and "I already had this" differ.</summary>
    public sealed record Replayed(TestCase View) : CaseWrite;

    /// <summary>An edited case, or one already in the status asked for (200).</summary>
    public sealed record Updated(TestCase View) : CaseWrite;

    public sealed record Deleted : CaseWrite;

    public string Name => GetType().Name.ToLowerInvariant();
}
