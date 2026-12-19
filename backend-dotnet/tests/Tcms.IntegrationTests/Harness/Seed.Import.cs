namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the feature import and bulk tests write past the API (plan 027 Q5): an edit made in the product, a lifecycle status
/// set directly, and the one role the catalogue has no persona for — every key the import asks about except
/// <c>library:manage</c>.
/// </summary>
public sealed partial class Seed
{
    /// <summary><paramref name="caseId"/> renamed to <paramref name="title"/>: an edit made in the product, written straight to the row.</summary>
    public Task CaseRenameAsync(Guid companyId, Guid caseId, string title, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case SET title = @title WHERE id = @case",
            cancellationToken,
            ("title", title),
            ("case", caseId));

    /// <summary><paramref name="caseId"/> in lifecycle status <paramref name="status"/>, whatever the ladder would have allowed.</summary>
    public Task CaseLifecycleAsync(Guid companyId, Guid caseId, string status, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case SET lifecycle_status = @status WHERE id = @case",
            cancellationToken,
            ("status", status),
            ("case", caseId));

    /// <summary>
    /// A project-scope role called <paramref name="name"/> holding exactly <paramref name="permissions"/>. No catalogue role holds
    /// <c>case:create</c> without <c>library:manage</c> (roles spec §A3 grants the two together), so the per-row refusal has no
    /// persona to drive it; the role is dropped by <see cref="DropCustomRoleAsync"/>. While it exists, both backends answer
    /// <c>500</c> to every request that renders the role catalogue (the name is outside the contract's closed <c>RoleName</c>),
    /// so a fixture that adds one is <c>[NonParallelizable]</c>.
    /// </summary>
    public async Task<Guid> CustomRoleAsync(string name, IReadOnlyList<string> permissions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        var id = ids.NewId();
        await using var connection = await OpenAsync(cancellationToken);
        await using (var role = new Npgsql.NpgsqlCommand(
                         "INSERT INTO role (id, scope, name, description, built_in) VALUES (@id, 'PROJECT', @name, 'Test fixture — 027 Q5.', false)",
                         connection))
        {
            role.Parameters.AddWithValue("id", id);
            role.Parameters.AddWithValue("name", name);
            await role.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var permission in permissions)
        {
            await using var grant = new Npgsql.NpgsqlCommand(
                "INSERT INTO role_permission (role_id, permission_key) VALUES (@role, @key) ON CONFLICT DO NOTHING", connection);
            grant.Parameters.AddWithValue("role", id);
            grant.Parameters.AddWithValue("key", permission);
            await grant.ExecuteNonQueryAsync(cancellationToken);
        }

        return id;
    }

    /// <summary>
    /// Removes <paramref name="roleId"/> and every assignment of it in <paramref name="companyId"/>, assignments first: the role's
    /// foreign key from <c>role_assignment</c> has no cascade. A role left behind reddens <c>SeedDataTests</c>, which counts the
    /// roles that are not built in, instance-wide.
    /// </summary>
    public async Task DropCustomRoleAsync(Guid companyId, Guid roleId, CancellationToken cancellationToken)
    {
        await InCompanyAsync(companyId, "DELETE FROM role_assignment WHERE role_id = @role", cancellationToken, ("role", roleId));
        await using var connection = await OpenAsync(cancellationToken);
        await using var role = new Npgsql.NpgsqlCommand("DELETE FROM role WHERE id = @role", connection);
        role.Parameters.AddWithValue("role", roleId);
        await role.ExecuteNonQueryAsync(cancellationToken);
    }
}
