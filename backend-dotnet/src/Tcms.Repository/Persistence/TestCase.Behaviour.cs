using Tcms.Repository.Cases;

namespace Tcms.Repository.Persistence;

/// <summary>
/// The Java <c>TestCase</c>'s factory and mutators. <see cref="LockVersion"/> moves by hand, once per save, as the Java
/// <c>@Version</c> did on the one flush: the mutator that opens a save bumps it, and the two that ride on a save do not.
/// </summary>
public sealed partial class TestCase
{
    public const string Draft = "DRAFT";

    /// <summary>A new case: <c>DRAFT</c>, version 1 (its row is written beside it), owned by its creator.</summary>
    /// <param name="companyId">The open company, never a request value.</param>
    internal static TestCase Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        string key,
        long keySeq,
        CaseEdit edit,
        Guid creatorId,
        string? idempotencyKey,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var created = new TestCase
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Key = key,
            KeySeq = keySeq,
            LifecycleStatus = Draft,
            CurrentVersionNo = 1,
            OwnerId = creatorId,
            CreatedAt = now.UtcDateTime,
            CreatedBy = creatorId,
            CreatedIdempotencyKey = idempotencyKey,
        };
        created.Assign(edit, creatorId, now);
        return created;
    }

    /// <summary>The authored content only: the status an ordinary edit could set would be an approval anyone grants by saving.</summary>
    internal void ApplyEdit(CaseEdit edit, Guid editorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(edit);
        Assign(edit, editorId, now);
        LockVersion++;
    }

    /// <summary>One status move: its own save, so its own bump.</summary>
    public void MoveToStatus(string status, Guid actorId, DateTimeOffset now)
    {
        LifecycleStatus = status;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }

    /// <summary>
    /// §6g's edit-after-approval demotion. It rides the edit's own save, so it does not bump again: the Java flushed once and
    /// <c>@Version</c> moved once.
    /// </summary>
    /// <summary>A bulk automation change: the status and its reason together, since the reason is allowed only beside <c>NOT_AUTOMATABLE</c>.</summary>
    public void ApplyAutomationStatus(string status, string? notAutomatableReason, Guid actorId, DateTimeOffset now)
    {
        AutomationStatus = status;
        NotAutomatableReason = notAutomatableReason;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }

    /// <summary>A bulk owner change; null clears the owner, which is meaningful and not "absent".</summary>
    public void AssignOwner(Guid? ownerId, Guid actorId, DateTimeOffset now)
    {
        OwnerId = ownerId;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }

    /// <summary>A bulk move into another folder.</summary>
    public void MoveToSuite(Guid suiteId, Guid actorId, DateTimeOffset now)
    {
        SuiteId = suiteId;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }

    public void ReturnToDraftWithEdit() => LifecycleStatus = Draft;

    /// <summary>Stamped by the same save as the edit that decided it.</summary>
    public void AdvanceVersion(int versionNo) => CurrentVersionNo = versionNo;

    public void SoftDelete(Guid actorId, DateTimeOffset now)
    {
        DeletedAt = now.UtcDateTime;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }

    private void Assign(CaseEdit edit, Guid editorId, DateTimeOffset now)
    {
        SuiteId = edit.SuiteId;
        Title = edit.Title;
        Description = edit.Description;
        Objective = edit.Objective;
        ExpectedOutcome = edit.ExpectedOutcome;
        StepFormat = edit.StepFormat.ToString();
        Priority = edit.Priority.ToString();
        Severity = edit.Severity?.ToString();
        AutomationStatus = edit.AutomationStatus.ToString();
        AutomationKey = edit.AutomationKey;
        NotAutomatableReason = edit.NotAutomatableReason;
        EstimatedDurationSec = edit.EstimatedDurationSec;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = editorId;
    }
}
