using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Changes a built-in role's qualifier for one permission and puts back what it found. <c>role_permission</c> is
/// instance-wide catalogue data with no <c>company_id</c>, so a qualifier left changed narrows a grant for every
/// test after it: the fixture's teardown calls <see cref="RestoreAsync"/>, and the test that changes it runs alone.
/// </summary>
public sealed class RoleQualifierOverride(string ownerConnectionString)
{
    private readonly List<(Guid RoleId, string PermissionKey, string Qualifier)> originals = [];

    public async Task SetAsync(Guid roleId, string permissionKey, string qualifier, CancellationToken cancellationToken)
    {
        var original = await UpdateAsync(roleId, permissionKey, qualifier, cancellationToken);
        originals.Add((roleId, permissionKey, original));
    }

    /// <summary>Puts every changed qualifier back, last change first.</summary>
    public async Task RestoreAsync(CancellationToken cancellationToken)
    {
        foreach (var (roleId, permissionKey, qualifier) in Enumerable.Reverse(originals))
        {
            await UpdateAsync(roleId, permissionKey, qualifier, cancellationToken);
        }

        originals.Clear();
    }

    private async Task<string> UpdateAsync(Guid roleId, string permissionKey, string qualifier, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            UPDATE role_permission AS changed SET qualifier = @qualifier
              FROM role_permission AS before
             WHERE changed.role_id = @role AND changed.permission_key = @key
               AND before.role_id = changed.role_id AND before.permission_key = changed.permission_key
            RETURNING before.qualifier
            """,
            connection);
        command.Parameters.AddWithValue("qualifier", qualifier);
        command.Parameters.AddWithValue("role", roleId);
        command.Parameters.AddWithValue("key", permissionKey);
        return await command.ExecuteScalarAsync(cancellationToken) as string
            ?? throw new InvalidOperationException($"Role {roleId} holds no {permissionKey} to qualify.");
    }
}
