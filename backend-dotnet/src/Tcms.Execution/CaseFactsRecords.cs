using Tcms.Http.Contract;

namespace Tcms.Execution;

/// <summary>
/// One pinned case version, as it read when it was authored — the Java <c>CaseFacts.PinnedCase</c>. The key and title are the
/// snapshot's too, so no field of an execution is a live lookup.
/// </summary>
public sealed record PinnedCase(
    string? CaseKey,
    long KeySeq,
    string? Title,
    int VersionNo,
    StepFormat StepFormat,
    IReadOnlyList<PinnedCondition> Preconditions,
    IReadOnlyList<PinnedCondition> Postconditions,
    IReadOnlyList<PinnedStep> Steps);

/// <summary>One step of a <see cref="PinnedCase"/> — the Java <c>CaseFacts.PinnedStep</c>. An absent table is null, never empty.</summary>
public sealed record PinnedStep(
    Guid? StepId,
    int Position,
    string? Keyword,
    string Action,
    string? TestData,
    string? ExpectedResult,
    string? DocString,
    IReadOnlyList<IReadOnlyList<string>>? DataTable);

/// <summary>One pre- or postcondition of a <see cref="PinnedCase"/> — the Java <c>ConditionRefView</c>.</summary>
public sealed record PinnedCondition(
    Guid? Id,
    int Position,
    Guid? ConditionId,
    string? Title,
    IReadOnlyList<string> Body,
    bool Inline,
    bool Inherited,
    string? InheritedFrom);

/// <summary>
/// One in-scope case with the suite it is filed in — the Java <c>CaseFacts.ScopedCase</c>, read live because a not-run case is
/// work outstanding. The three suite members are null together for a case filed in no suite.
/// </summary>
public sealed record ScopedCase(Guid Id, string Key, long KeySeq, string Title, Guid? SuiteId, string? SuiteKey, string? SuiteName);

/// <summary>When one version of a case or a suite was authored, by whom and why — the Java <c>CaseFacts.VersionMark</c>.</summary>
public sealed record VersionMark(int VersionNo, DateTimeOffset OccurredAt, Guid? AuthorId, string? ChangeComment);
