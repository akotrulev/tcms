namespace Tcms.ArchitectureTests;

/// <summary>
/// Plan 025 D8: a module in <c>src/</c> references only the foundation projects; everything else
/// crosses through the outbox. The composition root wires every module and is the one exception.
/// Nothing in <c>src/</c> references a project outside it (<c>tools/</c>, <c>tests/</c>).
/// </summary>
internal static class ModuleRules
{
    /// <summary>
    /// The foundation. A sixth entry is a decision that needs a paragraph in a plan, not an edit here:
    /// it is the bar the Java <c>ArchitectureRules.FOUNDATION_MODULES</c> set, carried over.
    /// </summary>
    public static readonly IReadOnlySet<string> FoundationModules = new HashSet<string>(StringComparer.Ordinal)
    {
        "Tcms.Http",
        "Tcms.Tenancy",
        "Tcms.Storage",
        "Tcms.Project",
        "Tcms.Identity",
    };

    public const string CompositionRoot = "Tcms.Server";

    /// <summary>
    /// Every module in <c>src/</c> but the composition root, and the projects it may reference: the Java
    /// <c>@ApplicationModule(allowedDependencies)</c> of each <c>package-info.java</c>, with <c>api</c> as
    /// <c>Tcms.Http</c>. Three rows differ from the Java. Two by an edge to <c>Tcms.Http</c>, which references nothing:
    /// <c>Tcms.Tenancy</c> (the outbox and the jobs use its ids and telemetry, plan 025 D36) and <c>Tcms.Storage</c>
    /// (<c>BlobUpload.Key</c> takes an <c>IIdGenerator</c>, B6). <c>Tcms.Integration</c> may reference all five foundation
    /// projects (plan 029 §3), where the Java allows it <c>api</c>, <c>tenancy</c> and <c>project</c>. A new module is a
    /// new row here, made on purpose, in the same change as its project — <see cref="ModuleStructureTests"/> fails until
    /// it is.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Declarations =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["Tcms.Http"] = Set(),
            ["Tcms.Tenancy"] = Set("Tcms.Http"),
            ["Tcms.Storage"] = Set("Tcms.Http", "Tcms.Tenancy"),
            ["Tcms.Project"] = Set("Tcms.Http", "Tcms.Tenancy"),
            ["Tcms.Identity"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Project", "Tcms.Storage"),
            ["Tcms.Auth"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Identity"),
            ["Tcms.Provisioning"] = Set("Tcms.Tenancy", "Tcms.Identity", "Tcms.Project", "Tcms.Storage"),
            ["Tcms.Repository"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Execution"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Documentation"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Assist"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Integration"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Tracker"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Work"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Reporting"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Storage", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Crm"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Time"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Staffing"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Identity", "Tcms.Project"),
            ["Tcms.Billing"] = Set("Tcms.Http", "Tcms.Tenancy", "Tcms.Identity", "Tcms.Project"),
        };

    /// <summary>
    /// Modules nothing but the composition root may reference. The foundation rule already refuses the edge; these name
    /// why. <c>Tcms.Auth</c> owns the session, and a module that can see the session will decide authorization itself
    /// instead of asking the permission evaluator. <c>Tcms.Provisioning</c> composes a company from tenancy, identity and
    /// project, and a second caller is a second provisioning path, one that creates a company without its vocabularies,
    /// counters or administrator. <c>Tcms.Integration</c> holds the outbound credentials and webhooks: a module that wants
    /// something sent records an outbox event, and one that wants a tracker binding asks <c>Tcms.Project</c>'s port.
    /// </summary>
    public static readonly IReadOnlySet<string> Leaves = Set("Tcms.Auth", "Tcms.Integration", "Tcms.Provisioning");

    public static IReadOnlyList<string> Violations(IEnumerable<ProjectNode> srcProjects) =>
        srcProjects.SelectMany(Check).ToList();

    /// <summary>A module's references outside its row of <see cref="Declarations"/>, and a module with no row.</summary>
    public static IReadOnlyList<string> UndeclaredReferences(IEnumerable<ProjectNode> srcProjects) =>
        srcProjects.Where(project => project.Name != CompositionRoot).SelectMany(CheckDeclaration).ToList();

    /// <summary>The cycles among <paramref name="projects"/>, each as the path that closes it.</summary>
    public static IReadOnlyList<string> Cycles(IReadOnlyList<ProjectNode> projects)
    {
        var edges = projects.ToDictionary(
            project => project.Name,
            project => project.References.Select(reference => Path.GetFileNameWithoutExtension(reference)).ToList(),
            StringComparer.Ordinal);
        var done = new HashSet<string>(StringComparer.Ordinal);
        var found = new List<string>();
        foreach (var start in edges.Keys.Order(StringComparer.Ordinal))
        {
            Visit(start, new List<string>(), edges, done, found);
        }

        return found;
    }

    private static void Visit(
        string node, List<string> path, Dictionary<string, List<string>> edges, HashSet<string> done, List<string> found)
    {
        var open = path.IndexOf(node);
        if (open >= 0)
        {
            found.Add(string.Join(" -> ", path.Skip(open).Append(node)));
            return;
        }

        if (done.Contains(node))
        {
            return;
        }

        path.Add(node);
        foreach (var next in edges.GetValueOrDefault(node) ?? [])
        {
            Visit(next, path, edges, done, found);
        }

        path.RemoveAt(path.Count - 1);
        done.Add(node);
    }

    private static IEnumerable<string> CheckDeclaration(ProjectNode project)
    {
        if (!Declarations.TryGetValue(project.Name, out var declared))
        {
            yield return $"{project.Path} has no row in ModuleRules.Declarations";
            yield break;
        }

        foreach (var target in project.References.Select(reference => Path.GetFileNameWithoutExtension(reference)))
        {
            if (!declared.Contains(target))
            {
                yield return $"{project.Path} references {target}, which its declaration does not name";
            }
        }
    }

    private static HashSet<string> Set(params string[] names) => new(names, StringComparer.Ordinal);

    private static IEnumerable<string> Check(ProjectNode project)
    {
        foreach (var reference in project.References)
        {
            var target = Path.GetFileNameWithoutExtension(reference);
            if (!reference.StartsWith("src/", StringComparison.Ordinal))
            {
                yield return $"{project.Path} references {reference}, outside src/";
            }
            else if (project.Name != CompositionRoot && !FoundationModules.Contains(target))
            {
                yield return $"{project.Path} references {target}, which is not a foundation module";
            }
        }
    }
}
