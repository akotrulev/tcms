namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What a migration left on a case, read as <c>tcms_owner</c> with the company set (plan 033 Q1); versions and titles are
/// <see cref="CaseWriteProbe"/>'s.
/// </summary>
public sealed class GherkinMigrationProbe(string ownerConnectionString)
{
    /// <summary>The steps in position order, each as <c>KEYWORD action</c>.</summary>
    public async Task<IReadOnlyList<string>> StepLinesOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(
            "SELECT coalesce(keyword, '*') || ' ' || action FROM test_step WHERE case_id = @case ORDER BY position",
            reader => reader.GetString(0),
            cancellationToken,
            ("case", caseId));
    }

    public Task<int> CurrentVersionNoOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, caseId, "SELECT current_version_no FROM test_case WHERE id = @case", reader => reader.GetInt32(0), cancellationToken);

    public Task<string> GherkinSourceOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, caseId, "SELECT gherkin_source FROM test_case WHERE id = @case", reader => reader.GetString(0), cancellationToken);

    private async Task<T> SingleAsync<T>(
        Guid companyId, Guid caseId, string sql, Func<Npgsql.NpgsqlDataReader, T> read, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var rows = await transaction.QueryAsync(sql, read, cancellationToken, ("case", caseId));
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"expected one case {caseId}, read {rows.Count}");
    }
}
