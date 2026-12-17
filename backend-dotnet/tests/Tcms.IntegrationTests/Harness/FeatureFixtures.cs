namespace Tcms.IntegrationTests.Harness;

/// <summary>The <c>.feature</c> files of the Java suite's <c>gherkin/import</c> resources, copied to the output under <c>Repository/Features/import</c> (plan 027 Q5).</summary>
public static class FeatureFixtures
{
    /// <summary>The text of the fixture called <paramref name="name"/> (<c>orders</c>), as the Java test read it.</summary>
    public static string Text(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Repository", "Features", "import", $"{name}.feature");
        return File.ReadAllText(path);
    }
}
