using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A company's <c>key_sequence</c> counters, read as the superuser.</summary>
public sealed class KeySequenceProbe(DbConnectionFactory connections)
{
    /// <summary>The next unreserved number of <paramref name="entityType"/> (<c>CASE</c> …) in <paramref name="companyId"/>.</summary>
    public async Task<long> NextValueAsync(Guid companyId, string entityType, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT next_value FROM key_sequence WHERE company_id = @company AND entity_type = @type", connection);
        read.Parameters.AddWithValue("company", companyId);
        read.Parameters.AddWithValue("type", entityType);
        return await read.ExecuteScalarAsync(cancellationToken) is long next
            ? next
            : throw new InvalidOperationException($"No {entityType} counter for company {companyId}.");
    }
}
