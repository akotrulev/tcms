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

    public static IReadOnlyList<string> Violations(IEnumerable<ProjectNode> srcProjects) =>
        srcProjects.SelectMany(Check).ToList();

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
