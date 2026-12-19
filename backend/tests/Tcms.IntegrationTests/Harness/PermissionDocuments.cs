using System.Text.RegularExpressions;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The three documents the seeded permission catalogue is compared against, parsed the way the Java
/// <c>SeedDataTest</c> parsed them: the contract's <c>PermissionKey</c> enum, the SPA's <c>permissionAreas</c>,
/// and roles spec §A3's matrix. A shape that no longer parses throws, naming the document — a parse that
/// skipped a row would read as universal agreement.
/// </summary>
public static partial class PermissionDocuments
{
    /// <summary>§A3's column headings and the seeded role each one is.</summary>
    public static readonly IReadOnlyDictionary<string, string> SpecColumns = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["IA"] = "Instance Admin",
        ["CA"] = "Company Admin",
        ["PM"] = "Project Manager",
        ["TL"] = "Test Lead",
        ["TE"] = "Test Engineer",
        ["AS"] = "Automation Service",
        ["V"] = "Viewer",
        ["AM"] = "Account Manager",
        ["FIN"] = "Finance",
        ["Every member"] = "Company Member",
    };

    public static async Task<IReadOnlyList<string>> ContractPermissionKeysAsync(CancellationToken cancellationToken)
    {
        var yaml = (await RepositoryFiles.ReadAllTextAsync(RepositoryFiles.Contract, cancellationToken)).ReplaceLineEndings("\n");
        var start = yaml.IndexOf("    PermissionKey:", StringComparison.Ordinal);
        var enumStart = start < 0 ? -1 : yaml.IndexOf("enum:", start, StringComparison.Ordinal);
        var end = enumStart < 0 ? -1 : yaml.IndexOf("\n    RoleAssignment:", enumStart, StringComparison.Ordinal);
        if (end < 0)
        {
            throw new InvalidOperationException(
                $"{RepositoryFiles.Contract}: PermissionKey's enum is no longer followed by RoleAssignment — fix this parse.");
        }

        var keys = QuotedListItem().Matches(yaml[enumStart..end]).Select(match => match.Groups[1].Value).ToList();
        return keys.Count > 0 ? keys : throw new InvalidOperationException($"Parsed no permission keys out of {RepositoryFiles.Contract}.");
    }

    public static async Task<IReadOnlyDictionary<string, string>> SpaPermissionAreasAsync(CancellationToken cancellationToken)
    {
        var typescript = (await RepositoryFiles.ReadAllTextAsync(RepositoryFiles.SpaPermissions, cancellationToken)).ReplaceLineEndings("\n");
        var start = typescript.IndexOf("export const permissionAreas = {", StringComparison.Ordinal);
        var end = start < 0
            ? -1
            : typescript.IndexOf("\n} as const satisfies Record<PermissionKey, Area>;", start, StringComparison.Ordinal);
        if (end < 0)
        {
            throw new InvalidOperationException(
                $"{RepositoryFiles.SpaPermissions}: permissionAreas no longer closes with `satisfies Record<PermissionKey, Area>` — "
                + "that clause is what makes the SPA's copy exhaustive.");
        }

        var areas = AreaEntry().Matches(typescript[start..end])
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value, StringComparer.Ordinal);
        return areas.Count > 0 ? areas : throw new InvalidOperationException($"Parsed no areas out of {RepositoryFiles.SpaPermissions}.");
    }

    /// <summary>§A3: for each seeded role, the keys its column marks with anything but <c>—</c>; and every key the tables name.</summary>
    public static async Task<SpecMatrix> RolesSpecMatrixAsync(CancellationToken cancellationToken)
    {
        var lines = await RepositoryFiles.ReadAllLinesAsync(RepositoryFiles.RolesSpec, cancellationToken);
        var start = HeadingIndex(lines, "### A3.");
        var end = HeadingIndex(lines, "### A4.");
        var held = SpecColumns.Values.ToDictionary(role => role, _ => new SortedSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        var keysSeen = new SortedSet<string>(StringComparer.Ordinal);
        IReadOnlyList<string> columns = [];
        foreach (var line in lines.Skip(start).Take(end - start))
        {
            if (!line.StartsWith('|'))
            {
                columns = [];
                continue;
            }

            var cells = CellsOf(line);
            if (cells.Count == 0)
            {
                continue;
            }

            if (cells[0] == "Permission")
            {
                columns = cells;
                continue;
            }

            if (columns.Count == 0 || cells.All(cell => Separator().IsMatch(cell)))
            {
                continue;
            }

            var keys = SpecKey().Matches(cells[0]).Select(match => match.Groups[1].Value).ToList();
            if (keys.Count == 0)
            {
                throw new InvalidOperationException(
                    $"§A3 row '{cells[0]}' declares no backticked permission key — the row shape changed.");
            }

            keysSeen.UnionWith(keys);
            for (var column = 1; column < columns.Count; column++)
            {
                if (columns[column] == "Covers")
                {
                    continue;
                }

                var role = SpecColumns.GetValueOrDefault(columns[column])
                    ?? throw new InvalidOperationException(
                        $"§A3 has a column headed '{columns[column]}' that names no seeded role: add it to SpecColumns, or take "
                        + "the decision a seventh tier needs first (spec §A2).");
                var cell = column < cells.Count ? cells[column] : "—";
                if (cell != "—")
                {
                    held[role].UnionWith(keys);
                }
            }
        }

        return new SpecMatrix(
            held.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<string>)pair.Value, StringComparer.Ordinal),
            keysSeen);
    }

    private static List<string> CellsOf(string row)
    {
        var parts = row.Split('|');
        return parts.Length < 3 ? [] : parts[1..^1].Select(part => part.Trim()).ToList();
    }

    private static int HeadingIndex(IReadOnlyList<string> lines, string heading)
    {
        var index = lines.ToList().FindIndex(line => line.StartsWith(heading, StringComparison.Ordinal));
        return index >= 0
            ? index
            : throw new InvalidOperationException($"{RepositoryFiles.RolesSpec} has no '{heading}' heading — fix this parse.");
    }

    [GeneratedRegex(@"- '([^']+)'", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedListItem();

    [GeneratedRegex(@"'([^']+)':\s*'([^']+)'", RegexOptions.CultureInvariant)]
    private static partial Regex AreaEntry();

    [GeneratedRegex(@"`([a-z]+:[a-z]+)`", RegexOptions.CultureInvariant)]
    private static partial Regex SpecKey();

    [GeneratedRegex(@"\A:?-+:?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Separator();
}

/// <summary>§A3 parsed: each seeded role's keys, and every key any of its tables names.</summary>
public sealed record SpecMatrix(IReadOnlyDictionary<string, IReadOnlySet<string>> Held, IReadOnlySet<string> Keys);

/// <summary>Where the seeded grants and §A3 disagree, sorted into divergences a decision explains and those none does.</summary>
public sealed record MatrixComparison(IReadOnlyList<string> Unexplained, IReadOnlyList<string> Explained)
{
    /// <summary>
    /// Compares each §A3 role's keys with what the database grants it, both ways. A cell named in
    /// <paramref name="divergenceByDecision"/> (<c>"Role / key"</c>) is explained, not a failure.
    /// </summary>
    public static MatrixComparison Of(
        SpecMatrix spec,
        IReadOnlyDictionary<string, IReadOnlySet<string>> seeded,
        IReadOnlySet<string> divergenceByDecision)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(seeded);
        ArgumentNullException.ThrowIfNull(divergenceByDecision);
        var unexplained = new SortedSet<string>(StringComparer.Ordinal);
        var explained = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (role, declared) in spec.Held)
        {
            var granted = seeded.GetValueOrDefault(role) ?? new HashSet<string>();
            var extra = granted.Except(declared).Select(key => (Key: key, How: "the database grants it and §A3's row says —"));
            var missing = declared.Except(granted).Select(key => (Key: key, How: "§A3 grants it and no migration seeds it"));
            foreach (var (key, how) in extra.Concat(missing))
            {
                var cell = $"{role} / {key}";
                if (divergenceByDecision.Contains(cell))
                {
                    explained.Add(cell);
                }
                else
                {
                    unexplained.Add($"{cell}: {how}");
                }
            }
        }

        return new MatrixComparison(unexplained.ToList(), explained.ToList());
    }
}
