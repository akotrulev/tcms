using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The Java <c>VerificationService</c>: which test cases verify which issues.</summary>
public interface IVerificationService
{
    /// <summary>The cases the issue is verified by.</summary>
    Task<TrackerGate<IReadOnlyList<IssueTestCase>>> ListAsync(Guid userId, string key, CancellationToken cancellationToken);

    /// <summary>Replaces the whole set of cases the issue is verified by.</summary>
    Task<TrackerGate<VerificationOutcome>> ReplaceAsync(
        Guid userId, string key, IssueTestCasesInput input, CancellationToken cancellationToken);

    /// <summary>Adds cases to those the issue is verified by; one already linked is kept.</summary>
    Task<TrackerGate<VerificationOutcome>> AddAsync(
        Guid userId, string key, IssueTestCasesInput input, CancellationToken cancellationToken);

    /// <summary>The same links read from the case's end, for every case of the project that has one.</summary>
    Task<TrackerGate<IReadOnlyList<CaseVerification>>> VerificationsInAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken);
}

/// <summary>The Java <c>VerificationService.Outcome</c>.</summary>
public abstract record VerificationOutcome
{
    private VerificationOutcome()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : VerificationOutcome;

    /// <summary>The write is in; the issue's linked cases after it, of a replacement and of an addition alike.</summary>
    public sealed record Replaced(IReadOnlyList<IssueTestCase> Views) : VerificationOutcome;

    /// <summary>Another writer linked the same case to the issue first.</summary>
    public sealed record Stale : VerificationOutcome;
}
