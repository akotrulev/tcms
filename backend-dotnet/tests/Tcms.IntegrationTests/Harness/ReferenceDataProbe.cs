using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the instance-level reference data — <c>permission</c>, <c>role</c>, <c>role_permission</c> — as
/// <c>tcms_app</c> with no company, the way the application reads it. Read-only: no test writes these rows.
/// </summary>
public sealed class ReferenceDataProbe(DbConnectionFactory connections)
{
    /// <summary>The keys granted to the built-in role named <paramref name="roleName"/>; a role with none is a fixture defect.</summary>
    public async Task<IReadOnlySet<string>> GrantsOfAsync(string roleName, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAppAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT rp.permission_key FROM role_permission rp JOIN role r ON r.id = rp.role_id WHERE r.name = @role",
            connection);
        read.Parameters.AddWithValue("role", roleName);
        var grants = new SortedSet<string>(StringComparer.Ordinal);
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            grants.Add(rows.GetString(0));
        }

        return grants.Count > 0
            ? grants
            : throw new InvalidOperationException($"Role '{roleName}' is seeded with no permission, or does not exist.");
    }

    /// <summary>Every seeded role's grants, keyed by role name.</summary>
    public async Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> AllGrantsAsync(
        IEnumerable<string> roleNames, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roleNames);
        var grants = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        foreach (var role in roleNames)
        {
            grants[role] = await GrantsOfAsync(role, cancellationToken);
        }

        return grants;
    }
}
