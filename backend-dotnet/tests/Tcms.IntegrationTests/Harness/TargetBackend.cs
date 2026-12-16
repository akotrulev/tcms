namespace Tcms.IntegrationTests.Harness;

/// <summary>Which backend the suite runs against (plan 025 D17).</summary>
public enum TargetBackend
{
    /// <summary>In process: <c>WebApplicationFactory&lt;Program&gt;</c> over a Testcontainers Postgres 17.</summary>
    Dotnet,

    /// <summary>The Java stack from <c>docker compose up</c> at the repo root, the reference.</summary>
    Java,
}
