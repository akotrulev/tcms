namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A project's issues and cases written by SQL, numbered as they are made: <c>KEY-1</c>, <c>KEY-2</c> and so on, and <c>TC-1</c>
/// onward for cases (plan 030 Q2). The fixtures of the board, rank and release tests.
/// </summary>
public sealed class IssueRows(Seed seed, Guid companyId, Guid projectId, string projectKey, CancellationToken cancellationToken)
{
    private long issueSequence;
    private long caseSequence;

    public Task<string> EpicAsync(string title) => AddAsync("Epic", title, null);

    public Task<string> StoryAsync(string title, string? parentKey = null) => AddAsync("Story", title, parentKey);

    /// <summary>A <c>Task</c>, which is a STORY-level type, not a TASK-level one.</summary>
    public Task<string> TaskAsync(string title, string? parentKey = null) => AddAsync("Task", title, parentKey);

    /// <summary>The one seeded TASK-level type.</summary>
    public Task<string> SubTaskAsync(string title, string parentKey) => AddAsync("Sub-task", title, parentKey);

    public async Task<string> AddAsync(string typeName, string title, string? parentKey)
    {
        var sequence = ++issueSequence;
        var key = $"{projectKey}-{sequence}";
        await seed.IssueRowAsync(companyId, projectId, key, sequence, typeName, title, parentKey, cancellationToken);
        return key;
    }

    /// <summary>A story assigned to <paramref name="assigneeId"/> at <paramref name="priority"/>.</summary>
    public async Task<string> AssignedStoryAsync(string title, Guid? assigneeId, string priority, string? parentKey = null)
    {
        var key = await StoryAsync(title, parentKey);
        await seed.AssignIssueRowAsync(companyId, key, assigneeId, priority, cancellationToken);
        return key;
    }

    public Task MoveAsync(string key, string statusName) =>
        seed.MoveIssueRowAsync(companyId, projectId, key, statusName, cancellationToken);

    public Task DoneAsync(string key) => MoveAsync(key, "Done");

    public Task LinkAsync(string key, Guid caseId) => seed.IssueCaseLinkRowAsync(companyId, key, caseId, cancellationToken);

    /// <summary>A case of the project, keyed <c>TC-n</c>.</summary>
    public async Task<SeededCase> CaseAsync(string title)
    {
        var sequence = ++caseSequence;
        var key = $"TC-{sequence}";
        var id = await seed.CaseAsync(companyId, projectId, new CaseRow(key, sequence, title), cancellationToken);
        return new SeededCase(id, key);
    }

    /// <summary>A case whose <c>case_health</c> says its last result was of <paramref name="statusKind"/>.</summary>
    public async Task<SeededCase> CaseLastSeenAsync(string title, string statusKind)
    {
        var seeded = await CaseAsync(title);
        await seed.CaseHealthResultAsync(companyId, projectId, seeded.Id, statusKind, cancellationToken);
        return seeded;
    }

    /// <summary>
    /// Verifies the issue by one new case for each of <paramref name="statusKinds"/>, each last seen with that kind; answers how many
    /// were linked.
    /// </summary>
    public async Task<int> LinkCasesLastSeenAsync(string key, params string[] statusKinds)
    {
        ArgumentNullException.ThrowIfNull(statusKinds);
        foreach (var statusKind in statusKinds)
        {
            await LinkAsync(key, (await CaseLastSeenAsync($"last {statusKind}", statusKind)).Id);
        }

        return statusKinds.Length;
    }
}

/// <summary>A case a fixture wrote: its id and its display key.</summary>
public sealed record SeededCase(Guid Id, string Key);
