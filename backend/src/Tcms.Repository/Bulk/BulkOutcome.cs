using Tcms.Http.Contract;

namespace Tcms.Repository.Bulk;

/// <summary>What a bulk request did — the Java <c>CaseBulkService.Outcome</c>, sealed so the endpoint's mapping is exhaustive.</summary>
internal abstract record BulkOutcome
{
    private BulkOutcome()
    {
    }

    /// <summary>The project is absent, another company's, or one the caller cannot see: one bodiless 404.</summary>
    public sealed record NotFound : BulkOutcome;

    /// <summary>Readable, and the permission this command needs is not held; the sentence depends on what the caller can do.</summary>
    public sealed record Forbidden(string Detail) : BulkOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : BulkOutcome;

    /// <summary>A write raced this one between its read and its commit; the transaction has rolled back.</summary>
    public sealed record Stale : BulkOutcome;

    /// <summary>The accounting: 200 for a preview and for a commit alike.</summary>
    public sealed record Done(BulkResult Result) : BulkOutcome;

    public string Name => GetType().Name.ToLowerInvariant();
}
