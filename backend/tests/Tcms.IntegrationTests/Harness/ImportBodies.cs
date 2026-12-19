namespace Tcms.IntegrationTests.Harness;

/// <summary>The request bodies the feature import tests send, member by member in the order the Java built them (plan 027 Q5): <c>files</c>, <c>suiteId</c>, <c>onExisting</c>, <c>mode</c>.</summary>
public static class ImportBodies
{
    /// <summary>A <c>PREVIEW</c> of the named fixtures under <c>features/</c>, skipping what exists.</summary>
    public static CaseBody Preview(params string[] names) => Request("PREVIEW", "SKIP", null, names.Select(Feature));

    /// <summary>An <c>APPLY</c> of the named fixtures under <c>features/</c>, skipping what exists.</summary>
    public static CaseBody Apply(params string[] names) => Request("APPLY", "SKIP", null, names.Select(Feature));

    public static CaseBody Request(string mode, string onExisting, Guid? suiteId, IEnumerable<CaseBody> files) =>
        new CaseBody()
            .With("files", files)
            .With("suiteId", suiteId?.ToString("D"))
            .With("onExisting", onExisting)
            .With("mode", mode);

    /// <summary>The fixture <paramref name="name"/> as the file <c>features/{name}.feature</c>.</summary>
    public static CaseBody Feature(string name) => File($"features/{name}.feature", FeatureFixtures.Text(name));

    public static CaseBody File(string path, string content) => new CaseBody().With("path", path).With("content", content);
}
