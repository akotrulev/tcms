using System.Text.RegularExpressions;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The deliberate instance-level tables, read from the table under "Deliberate instance-level tables" in ERD
/// §0.1 — the schema tests' exception list, kept in one place so a decision recorded there is the decision the
/// tests enforce (plan 025 Q2). The Java test kept a second, hand-written copy of this list.
/// </summary>
/// <remarks>
/// One translation, plan 025 D5: the ERD names Flyway's journal, <c>flyway_schema_history</c>; the .NET
/// migrator's journal is <see cref="TcmsMigrator.JournalTable"/>, the same infrastructure row under its own name.
/// </remarks>
public static partial class ErdExceptionList
{
    private const string FlywayJournal = "flyway_schema_history";
    private const string TableHeading = "**Deliberate instance-level tables";

    public static async Task<IReadOnlySet<string>> ReadAsync(CancellationToken cancellationToken)
    {
        var lines = await RepositoryFiles.ReadAllLinesAsync(RepositoryFiles.ErdSpec, cancellationToken);
        var heading = lines.ToList().FindIndex(line => line.StartsWith(TableHeading, StringComparison.Ordinal));
        if (heading < 0)
        {
            throw new InvalidOperationException(
                $"{RepositoryFiles.ErdSpec} has no line starting '{TableHeading}': fix this parse rather than the comparison.");
        }

        var tables = lines
            .Skip(heading + 1)
            .SkipWhile(line => !line.StartsWith('|'))
            .TakeWhile(line => line.StartsWith('|'))
            .Select(line => TableCell().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups["table"].Value)
            .Select(table => table == FlywayJournal ? TcmsMigrator.JournalTable : table)
            .ToHashSet(StringComparer.Ordinal);
        if (tables.Count == 0)
        {
            throw new InvalidOperationException(
                $"The exception table in {RepositoryFiles.ErdSpec} §0.1 parsed as empty: fix this parse rather than the comparison.");
        }

        return tables;
    }

    [GeneratedRegex(@"\A\|\s*`(?<table>[a-z_]+)`\s*\|", RegexOptions.CultureInvariant)]
    private static partial Regex TableCell();
}
