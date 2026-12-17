using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads case rows as <c>tcms_owner</c> on the target's database, inside a transaction set to the company — the view a session
/// of that company has, with row-level security in force (plan 027 Q2). What the Java search test took as the container
/// superuser, to show that the rows a caller must not receive are in the caller's own company and so are not what keeps them
/// out.
/// </summary>
public sealed class CaseProbe(string ownerConnectionString)
{
    /// <summary>How many live cases of <paramref name="companyId"/>, in any project, carry <paramref name="text"/> in their title (any case).</summary>
    public async Task<long> LiveTitleMatchesAsync(Guid companyId, string text, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var scope = new NpgsqlCommand("SELECT set_config('app.current_company', @company, true)", connection, transaction))
        {
            scope.Parameters.AddWithValue("company", companyId.ToString("D"));
            await scope.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var count = new NpgsqlCommand(
            "SELECT count(*) FROM test_case WHERE deleted_at IS NULL AND lower(title) LIKE '%' || lower(@text) || '%'",
            connection,
            transaction);
        count.Parameters.AddWithValue("text", text);
        return (long)(await count.ExecuteScalarAsync(cancellationToken))!;
    }
}
