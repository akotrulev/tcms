using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>The five values a repository write replaces, member by member, so a test decides whether <c>stackId</c> is sent (plan 036 Q1).</summary>
public static class RepositoryBodies
{
    public static CaseBody Replacement(string name) =>
        new CaseBody()
            .With("name", name)
            .With("url", $"https://git.example.test/{name}.git")
            .With("defaultBranch", "main")
            .With("subdirectory", "/")
            .With("buildCommand", "make build");
}
