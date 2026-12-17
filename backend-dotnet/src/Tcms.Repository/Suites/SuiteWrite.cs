using Tcms.Http.Contract;

namespace Tcms.Repository.Suites;

/// <summary>What a suite write did — the Java <c>SuiteWriteService.Outcome</c> and <c>SuiteStatusService.Outcome</c> in one sealed family, so an endpoint's mapping is exhaustive.</summary>
internal abstract record SuiteWrite
{
    private SuiteWrite()
    {
    }

    /// <summary>Unreachable project, or a suite that is not live in it: one bodiless 404.</summary>
    public sealed record NotFound : SuiteWrite;

    /// <summary>Readable, and the permission this action needs is not held.</summary>
    public sealed record Forbidden : SuiteWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : SuiteWrite;

    /// <summary>The client's <c>If-Match</c> did not match the stored <c>lockVersion</c>, or a write raced this one.</summary>
    public sealed record Stale : SuiteWrite;

    /// <summary>The delete was refused because the suite still holds filed cases. The count, not a sentence: the wording is the endpoint's.</summary>
    public sealed record NotEmpty(long Cases) : SuiteWrite;

    /// <summary>A status move the suite's state or the project's review policy refuses (409).</summary>
    public sealed record Refused(string Message) : SuiteWrite;

    /// <summary>A new suite (201).</summary>
    public sealed record Created(Suite View) : SuiteWrite;

    /// <summary>A retry of a create that already succeeded (200, no <c>Location</c>), so "I made this" and "I already had this" differ.</summary>
    public sealed record Replayed(Suite View) : SuiteWrite;

    /// <summary>A renamed or moved suite, or one already in the status asked for (200).</summary>
    public sealed record Updated(Suite View) : SuiteWrite;

    public sealed record Deleted : SuiteWrite;

    public string Name => GetType().Name.ToLowerInvariant();
}
