using Tcms.Execution.Runs;
using Tcms.Http;

namespace Tcms.Execution.Persistence;

public sealed partial class TestRun
{
    /// <summary>
    /// A new run: not started, because a run starts with its first recorded result, not with the click that made it. The
    /// release sort key is derived from the release in the one statement that sets either, so the two cannot disagree.
    /// </summary>
    /// <param name="creatorId">Null for a scheduled run: nobody performed the act.</param>
    internal static TestRun Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid configurationId,
        string key,
        long keySeq,
        RunEdit edit,
        string source,
        string? scopeRequest,
        Guid? creatorId,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            PlanId = edit.PlanId,
            ConfigurationId = configurationId,
            Key = key,
            KeySeq = keySeq,
            Name = edit.Name,
            Status = RunStatus.NotStarted,
            ReleaseVersion = edit.ReleaseVersion,
            ReleaseSortKey = Http.ReleaseSortKey.Of(edit.ReleaseVersion),
            ReleaseStack = edit.ReleaseStack,
            BuildNumber = edit.BuildNumber,
            CommitSha = edit.CommitSha,
            Branch = edit.Branch,
            Source = source,
            ScopeRequest = scopeRequest,
            CreatedAt = now.UtcDateTime,
            CreatedBy = creatorId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = creatorId,
            CreatedIdempotencyKey = idempotencyKey,
        };

    /// <summary>
    /// A move <see cref="RunLifecycle"/> has already ruled legal. <c>completed_at</c> follows the target both ways, so a reopened
    /// run carries no end; <c>started_at</c> is never touched here, so a start this write did not read survives it.
    /// </summary>
    internal void ApplyStatus(string target, Guid actorId, DateTimeOffset now)
    {
        Status = target;
        CompletedAt = RunLifecycle.IsClosed(target) ? now.UtcDateTime : null;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
    }
}
