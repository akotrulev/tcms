namespace Tcms.IntegrationTests.Harness;

/// <summary>What the rollup agreement's controls read, as <c>tcms_owner</c> with the company set (plan 028 Q4).</summary>
public sealed class RollupProbe(string ownerConnectionString)
{
    public static string TableName(RollupTable table) => table switch
    {
        RollupTable.SuiteRunSummary => "suite_run_summary",
        RollupTable.PlanSnapshot => "plan_snapshot",
        _ => throw new ArgumentOutOfRangeException(nameof(table), table, "not a rollup table"),
    };

    /// <summary>The executions of the case that carry a verdict.</summary>
    public Task<long> VerdictCountAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        CountAsync(
            companyId,
            "SELECT count(*) FROM test_execution WHERE case_id = @id AND status_id IS NOT NULL",
            cancellationToken,
            ("id", caseId));

    /// <summary>The cases filed in the suite.</summary>
    public Task<long> FiledCountAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM test_case WHERE suite_id = @id", cancellationToken, ("id", suiteId));

    public Task<long> RowCountAsync(Guid companyId, RollupTable table, CancellationToken cancellationToken) =>
        CountAsync(companyId, $"SELECT count(*) FROM {TableName(table)}", cancellationToken);

    private async Task<long> CountAsync(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return (await transaction.QueryAsync(sql, reader => reader.GetInt64(0), cancellationToken, parameters))[0];
    }
}
