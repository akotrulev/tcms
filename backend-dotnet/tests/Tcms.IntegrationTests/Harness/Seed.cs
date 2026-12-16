using Npgsql;
using NpgsqlTypes;
using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Writes fixtures by SQL as <c>tcms_owner</c> — the same statements against either target's database,
/// since the schema is the same (plan 025 D17). Every id is a fresh UUIDv7, so no test ever meets another
/// test's rows and the suite runs in any order and in parallel.
/// </summary>
/// <remarks>
/// The owner is policed by <c>FORCE ROW LEVEL SECURITY</c> like everyone but the superuser, so a
/// company-owned row is written inside a transaction that sets <c>app.current_company</c> to the row's own
/// company — the policy's <c>USING</c> clause doubles as its insert check. <c>company</c>, <c>app_user</c>
/// and <c>instance_role_assignment</c> are outside RLS (ERD §0.1) and need no company.
/// </remarks>
public sealed class Seed(string ownerConnectionString, IIdGenerator ids)
{
    /// <summary>The Instance Admin role, from V1's reference data.</summary>
    public static readonly Guid InstanceAdminRoleId = Guid.Parse("10000000-0000-4000-8000-000000000001");

    /// <summary>The action every seeded audit event carries, so two companies' rows look alike.</summary>
    public const string SeededAction = "q1.seeded";

    public async Task<Guid> CompanyAsync(CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await using var connection = await OpenAsync(cancellationToken);
        await using var insert = new NpgsqlCommand(
            "INSERT INTO company (id, slug, display_name) VALUES (@id, @slug, 'Seeded Company')", connection);
        insert.Parameters.AddWithValue("id", id);
        insert.Parameters.AddWithValue("slug", $"seed-{id:N}");
        await insert.ExecuteNonQueryAsync(cancellationToken);
        return id;
    }

    /// <summary>
    /// One <c>audit_event</c> in <paramref name="companyId"/>. Two companies' events differ only in
    /// <paramref name="marker"/> (its <c>request_id</c>), so a leak is visible as the wrong marker.
    /// </summary>
    public async Task<Guid> AuditEventAsync(Guid companyId, string marker, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var company = new NpgsqlCommand(
                         "SELECT set_config('app.current_company', @company, true)", connection, transaction))
        {
            company.Parameters.AddWithValue("company", companyId.ToString("D"));
            await company.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var insert = new NpgsqlCommand(
                         """
                         INSERT INTO audit_event (id, company_id, action, target_type, target_ids, request_id)
                         VALUES (@id, @company, @action, 'COMPANY', @targets, @marker)
                         """,
                         connection,
                         transaction))
        {
            insert.Parameters.AddWithValue("id", id);
            insert.Parameters.AddWithValue("company", companyId);
            insert.Parameters.AddWithValue("action", SeededAction);
            insert.Parameters.AddWithValue("targets", NpgsqlDbType.Array | NpgsqlDbType.Uuid, new[] { companyId });
            insert.Parameters.AddWithValue("marker", marker);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    /// <summary>A user holding Instance Admin — a SYSTEM grant, readable before any company exists.</summary>
    public async Task<Guid> InstanceGrantAsync(CancellationToken cancellationToken)
    {
        var userId = ids.NewId();
        var grantId = ids.NewId();
        await using var connection = await OpenAsync(cancellationToken);
        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO app_user (id, email, canonical_name, status) VALUES (@user, @email, 'Seeded Operator', 'ACTIVE');
            INSERT INTO instance_role_assignment (id, role_id, user_id) VALUES (@grant, @role, @user);
            """,
            connection);
        insert.Parameters.AddWithValue("user", userId);
        insert.Parameters.AddWithValue("email", $"{userId:N}@seed.example.test");
        insert.Parameters.AddWithValue("grant", grantId);
        insert.Parameters.AddWithValue("role", InstanceAdminRoleId);
        await insert.ExecuteNonQueryAsync(cancellationToken);
        return grantId;
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
