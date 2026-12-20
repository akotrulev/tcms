using Tcms.Http.Contract;

namespace Tcms.Tracker.Workflow;

/// <summary>A stored status as the role rules need it: its id, its name for the sentence, and the role it holds, if any.</summary>
internal sealed record StatusRoleFact(Guid Id, string Name, IssueStatusRole? Role);
