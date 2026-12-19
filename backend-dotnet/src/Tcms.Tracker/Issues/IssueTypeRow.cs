using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>A type row, flattened, so <see cref="IssueEdit"/> can be pure.</summary>
internal sealed record IssueTypeRow(Guid Id, string Name, IssueLevel Level, bool CountsTowardCompletion);
