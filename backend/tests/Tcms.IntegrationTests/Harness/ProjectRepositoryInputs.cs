using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Repository bodies as the Java <c>ProjectRepoTest</c> wrote them (plan 026 Q5).</summary>
public static class ProjectRepositoryInputs
{
    /// <summary><c>git@github.com:northwind/&lt;name&gt;.git</c> on <c>main</c> at <c>/</c>, built by <paramref name="buildCommand"/>.</summary>
    public static ProjectRepositoryInput Northwind(string name, string buildCommand)
    {
        ArgumentNullException.ThrowIfNull(name);
        return new ProjectRepositoryInput(buildCommand, "main", name, null, "/", $"git@github.com:northwind/{name.Trim()}.git");
    }
}
