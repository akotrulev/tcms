using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// What <c>POST /imports</c> refuses before it records a run — the pure half of the Java <c>ImportRunService</c>. Everything
/// answerable without the whole snapshot is answered then, so nobody is told a migration started that never could finish.
/// </summary>
internal static class ImportRunRules
{
    private const int MaxReportedStatuses = 10;

    /// <summary>Everything answerable without dialling anything: every missing part at once.</summary>
    public static bool TryConfirm(
        ImportStartBody body,
        [NotNullWhen(true)] out ConfirmedImport? confirmed,
        out IReadOnlyDictionary<string, IReadOnlyList<string>> errors)
    {
        var found = new FieldErrors();
        var connection = string.IsNullOrWhiteSpace(body.Connection?.SiteUrl) ? null : body.Connection.Read();
        if (connection is null)
        {
            found.Add("connection", ImportConnectionBody.Incomplete);
        }

        if (string.IsNullOrWhiteSpace(body.SourceProjectKey))
        {
            found.Add("sourceProjectKey", "Name the project to import from.");
        }

        var options = body.Options is { LabelPerSprint: { } perSprint, PreserveBacklogOrder: { } keepOrder }
            ? new ImportOptions(perSprint, keepOrder)
            : null;
        if (options is null)
        {
            found.Add("options", "Send both options. A dropped boolean would default to false, and one of the two defaults to true.");
        }

        if (body.StatusMapping is not { Count: > 0 })
        {
            found.Add(
                "statusMapping",
                "Map every status the source project uses onto one of this project's. Nothing is defaulted: an unmapped status "
                + "would put its issues in the wrong column of a board.");
        }

        errors = found.ToDictionary();
        confirmed = found.IsEmpty
            ? new ConfirmedImport(
                connection!,
                body.SourceProjectKey!,
                [.. body.StatusMapping!.Select(entry => entry ?? new StatusMappingBody())],
                options!)
            : null;
        return found.IsEmpty;
    }

    /// <summary>A status is mapped onto one of the project's own, never onto another project's. Null when all are.</summary>
    public static string? ForeignTargets(IReadOnlyList<StatusMappingBody> mapping, IReadOnlySet<Guid> projectStatusIds)
    {
        var foreign = mapping
            .Where(entry => entry.TargetStatusId is not { } target || !projectStatusIds.Contains(target))
            .Select(entry => entry.TargetStatusId)
            .Distinct()
            .Count();
        return foreign == 0
            ? null
            : $"{foreign} of those target statuses do not belong to this project. A status is mapped onto one of this project's "
              + "own, and never onto one the import would have to create.";
    }

    /// <summary>Every status the source's workflow defines needs a line, whether or not an issue is in it. Null when all have one.</summary>
    public static string? Unmapped(IReadOnlyList<string> sourceStatusNames, IReadOnlyList<StatusMappingBody> mapping)
    {
        var mapped = mapping.Select(entry => ImportNames.Key(entry.SourceStatusName)).ToHashSet(ImportNames.Comparer);
        var unmapped = sourceStatusNames.Where(name => !mapped.Contains(ImportNames.Key(name))).ToList();
        if (unmapped.Count == 0)
        {
            return null;
        }

        var more = unmapped.Count > MaxReportedStatuses ? $" and {unmapped.Count - MaxReportedStatuses} more" : string.Empty;
        return $"These source statuses have no mapping: {string.Join(", ", unmapped.Take(MaxReportedStatuses))}{more}. Every one "
            + "of them has to name one of this project's statuses before the import can start.";
    }

    public static string OverCap(int sourceIssues, int maxIssues) =>
        $"That project holds {sourceIssues} issues and this instance imports at most {maxIssues} in one run.";
}
