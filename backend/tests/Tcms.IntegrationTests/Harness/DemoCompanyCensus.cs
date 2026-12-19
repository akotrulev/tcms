namespace Tcms.IntegrationTests.Harness;

/// <summary>What one demo company holds, as <see cref="DemoSeedProbe"/> read it (plan 033 Q1).</summary>
public sealed record DemoCompanyCensus
{
    public required IReadOnlyList<string> People { get; init; }

    public required IReadOnlyList<string> Grants { get; init; }

    public required IReadOnlyList<string> Projects { get; init; }

    public required IReadOnlyList<string> SuitesAndCases { get; init; }

    public required IReadOnlyList<string> Lifecycle { get; init; }

    public required IReadOnlyList<string> Runs { get; init; }

    public required IReadOnlyList<string> Plans { get; init; }

    public required IReadOnlyList<string> DocPages { get; init; }

    public required IReadOnlyList<string> Issues { get; init; }

    public required IReadOnlyList<string> Teams { get; init; }

    public required IReadOnlyList<string> Clients { get; init; }

    public required IReadOnlyList<string> BudgetsAndExpenses { get; init; }

    public required IReadOnlyList<string> Invoices { get; init; }

    public required IReadOnlyList<string> Time { get; init; }

    public required IReadOnlyList<string> Staffing { get; init; }

    public required IReadOnlyList<string> Catalogue { get; init; }
}
