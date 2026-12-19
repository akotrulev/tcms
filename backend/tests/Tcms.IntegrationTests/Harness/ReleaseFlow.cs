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
    public Task<TrackerGate<ReleaseOutcome>> CreateAsync(string version, int? targetInDays = null) =>
        services.CallAsync<IReleaseService, TrackerGate<ReleaseOutcome>>(
            releases => releases.CreateAsync(
                userId,
                projectId,
                new ReleaseInput(null, targetInDays is { } days ? new DateTimeOffset(now.UtcDateTime.Date.AddDays(days), TimeSpan.Zero) : null, version),
                cancellationToken),
            cancellationToken);

    /// <summary>A release called <paramref name="version"/>, created; answers its id.</summary>
    public async Task<Guid> ReleaseAsync(string version, int? targetInDays = null) =>
        TrackerAnswers.Arm<ReleaseOutcome.Written, ReleaseOutcome>(await CreateAsync(version, targetInDays)).View.Id;

    public async Task<IReadOnlyList<ReleaseSummary>> ListAsync() =>
        TrackerAnswers.Allowed(await services.CallAsync<IReleaseService, TrackerGate<IReadOnlyList<ReleaseSummary>>>(
            releases => releases.ListAsync(userId, projectId, cancellationToken), cancellationToken));

    public async Task<Release> PublishAsync(Guid releaseId)
    {
        var gate = await services.CallAsync<IReleaseService, TrackerGate<ReleaseOutcome>>(
            releases => releases.PublishAsync(userId, releaseId, cancellationToken), cancellationToken);
        return TrackerAnswers.Arm<ReleaseOutcome.Written, ReleaseOutcome>(gate).View;
    }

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

    /// <summary>A story targeted at <paramref name="releaseId"/> and put in <c>Done</c>.</summary>
    public async Task<string> DoneStoryAsync(Guid releaseId, string title)
    {
        var key = await TargetedStoryAsync(releaseId, title);
        await issues.DoneAsync(key);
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
