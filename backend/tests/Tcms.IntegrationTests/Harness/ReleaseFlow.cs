using Tcms.Http.Contract;
using Tcms.Tracker;
using Tcms.Tracker.Releases;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Releases, their scope and their verification, driven through the services as one person (plan 030 Q2).</summary>
public sealed class ReleaseFlow(
    TrackerServices services,
    Seed seed,
    IssueRows issues,
    Guid companyId,
    Guid projectId,
    Guid userId,
    DateTimeOffset now,
    CancellationToken cancellationToken)
{
    /// <summary>An open release called <paramref name="version"/> in a stack of its own, targeted in <paramref name="targetInDays"/> days; answers its id.</summary>
    public Task<Guid> ReleaseAsync(string version, int? targetInDays = null) =>
        seed.StackedReleaseAsync(
            companyId,
            projectId,
            version,
            targetInDays is { } days ? DateOnly.FromDateTime(now.UtcDateTime.Date.AddDays(days)) : null,
            now,
            cancellationToken);

    public async Task<IReadOnlyList<ReleaseSummary>> ListAsync() =>
        TrackerAnswers.Allowed(await services.CallAsync<IReleaseService, TrackerGate<IReadOnlyList<ReleaseSummary>>>(
            releases => releases.ListAsync(userId, projectId, null, null, cancellationToken), cancellationToken));

    public async Task<ReleaseReadiness> ReadinessAsync(Guid releaseId) =>
        TrackerAnswers.Allowed(await services.CallAsync<IReadinessService, TrackerGate<ReleaseReadiness>>(
            readiness => readiness.ReadinessAsync(userId, releaseId, cancellationToken), cancellationToken));

    /// <summary>A story targeted at <paramref name="releaseId"/>, in <c>New</c>.</summary>
    public async Task<string> TargetedStoryAsync(Guid releaseId, string title)
    {
        var key = await issues.StoryAsync(title);
        await seed.TargetIssueRowAsync(companyId, key, releaseId, cancellationToken);
        return key;
    }

    /// <summary>A story targeted at <paramref name="releaseId"/>, put in <c>Done</c> and moved into the release.</summary>
    public async Task<string> DoneStoryAsync(Guid releaseId, string title)
    {
        var key = await TargetedStoryAsync(releaseId, title);
        await issues.DoneAsync(key);
        await seed.IncludeIssueRowAsync(companyId, key, cancellationToken);
        return key;
    }

    public Task<TrackerGate<VerificationOutcome>> VerifyAsync(string key, params Guid[] caseIds) =>
        services.CallAsync<IVerificationService, TrackerGate<VerificationOutcome>>(
            verification => verification.ReplaceAsync(userId, key, new IssueTestCasesInput(caseIds), cancellationToken), cancellationToken);

    /// <summary>Verifies the issue by <paramref name="caseIds"/>; the set must be accepted.</summary>
    public async Task VerifiedByAsync(string key, params Guid[] caseIds) =>
        TrackerAnswers.Arm<VerificationOutcome.Replaced, VerificationOutcome>(await VerifyAsync(key, caseIds));

    public async Task<IReadOnlyList<CaseVerification>> VerificationsAsync() =>
        TrackerAnswers.Allowed(await services.CallAsync<IVerificationService, TrackerGate<IReadOnlyList<CaseVerification>>>(
            verification => verification.VerificationsInAsync(userId, projectId, cancellationToken), cancellationToken));

    /// <summary>A verdict recorded <paramref name="hoursAgo"/> hours ago against release <paramref name="version"/>.</summary>
    public Task ResultAsync(Guid caseId, string version, string statusKind, int hoursAgo) =>
        seed.ReleaseResultRowAsync(
            companyId, projectId, caseId, version, statusKind, statusKind == "PASSED", now.AddHours(-hoursAgo), cancellationToken);
}
