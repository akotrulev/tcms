using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>IssueType</c>. A type is never removed: every issue points at one.</summary>
public sealed partial class IssueType
{
    /// <summary>Spike's icon: the contract has no icon code, so a new type cannot name its own.</summary>
    private const string UnchosenIcon = "?";

    internal static IssueType Create(
        Guid id, Guid companyId, Guid projectId, string name, IssueLevel level, bool countsTowardCompletion, int position) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Name = name,
            Level = level.ToString(),
            CountsTowardCompletion = countsTowardCompletion,
            IconCode = UnchosenIcon,
            Position = position,
        };

    /// <summary>A renamed type keeps its icon, its level and whether it counts.</summary>
    internal void Rename(string name, int position)
    {
        Name = name;
        Position = position;
    }
}
