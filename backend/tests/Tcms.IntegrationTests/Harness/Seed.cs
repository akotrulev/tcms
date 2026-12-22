using Npgsql;
using NpgsqlTypes;
using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Writes fixtures by SQL as <c>tcms_owner</c> — against the run's database (plan 025 D17).
/// Every id is a fresh UUIDv7, so no test ever meets another
/// test's rows and the suite runs in any order and in parallel.
/// </summary>
/// <remarks>
/// The owner is policed by <c>FORCE ROW LEVEL SECURITY</c> like everyone but the superuser, so a
/// company-owned row is written inside a transaction that sets <c>app.current_company</c> to the row's own
/// company — the policy's <c>USING</c> clause doubles as its insert check. <c>company</c>, <c>app_user</c>
/// and <c>instance_role_assignment</c> are outside RLS (ERD §0.1) and need no company.
/// </remarks>
public sealed partial class Seed(string ownerConnectionString, IIdGenerator ids)
{
    // Pooled, because every statement is its own transaction on its own connection: unpooled, a case write fixture of fifty
    // statements per test opens fifty sockets, and the Repository filter's four hundred tests exhaust the ephemeral ports of a
    // macOS machine within one TIME_WAIT window (EADDRNOTAVAIL, 027 Q3). Each statement sets the company with a transaction-local
    // set_config, so nothing a pooled session keeps can reach the next statement.
    private readonly string pooledConnectionString =
        new NpgsqlConnectionStringBuilder(ownerConnectionString) { Pooling = true, MaxPoolSize = 20 }.ConnectionString;

    /// <summary>The Instance Admin role, from V1's reference data.</summary>
    public static readonly Guid InstanceAdminRoleId = Guid.Parse("10000000-0000-4000-8000-000000000001");

    /// <summary>The action every seeded audit event carries, so two companies' rows look alike.</summary>
    public const string SeededAction = "q1.seeded";

    public async Task<Guid> CompanyAsync(CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await using var connection = await OpenAsync(cancellationToken);
        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO company (id, slug, display_name, time_enabled, staffing_enabled, clients_enabled, billing_enabled)
            VALUES (@id, @slug, 'Seeded Company', true, true, true, true)
            """,
            connection);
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
            INSERT INTO instance_role_assignment (id, role_id, user_id, granted_at) VALUES (@grant, @role, @user, 'epoch');
            """,
            connection);
        insert.Parameters.AddWithValue("user", userId);
        insert.Parameters.AddWithValue("email", $"{userId:N}@seed.example.test");
        insert.Parameters.AddWithValue("grant", grantId);
        insert.Parameters.AddWithValue("role", InstanceAdminRoleId);
        await insert.ExecuteNonQueryAsync(cancellationToken);
        return grantId;
    }

    /// <summary>A project in <paramref name="companyId"/>, keyed <paramref name="key"/>, in the first of the eight colours.</summary>
    public async Task<Guid> ProjectAsync(Guid companyId, string key, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO project (id, company_id, key, name, color) VALUES (@id, @company, @key, 'Seeded Project', 'project-1')",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("key", key));
        return id;
    }

    /// <summary>A root suite <c>TS-1</c> in <paramref name="projectId"/>.</summary>
    public async Task<Guid> SuiteAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO suite (id, company_id, project_id, key, key_seq, name) VALUES (@id, @company, @project, 'TS-1', 1, 'Root')",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId));
        return id;
    }

    /// <summary>A case <c>TC-1</c> in <paramref name="suiteId"/>, titled <paramref name="title"/>.</summary>
    public async Task<Guid> CaseAsync(Guid companyId, Guid projectId, Guid suiteId, string title, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO test_case (id, company_id, project_id, suite_id, key, key_seq, title)
            VALUES (@id, @company, @project, @suite, 'TC-1', 1, @title)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("suite", suiteId),
            ("title", title));
        return id;
    }

    /// <summary>What <c>provision-company</c> seeds: the company's vocabulary and its display-key counters.</summary>
    public Task CompanyDefaultsAsync(Guid companyId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId, "SELECT tcms_seed_company_defaults(@company)", cancellationToken, ("company", companyId));

    /// <summary>What creating a project seeds: its statuses, its default configuration and its Feature dimension.</summary>
    public Task ProjectDefaultsAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "SELECT tcms_seed_project_defaults(@company, @project)",
            cancellationToken,
            ("company", companyId),
            ("project", projectId));

    /// <summary>An invited user with no password and no membership: a subject for grants.</summary>
    public async Task<Guid> UserAsync(CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await using var connection = await OpenAsync(cancellationToken);
        await using var insert = new NpgsqlCommand(
            "INSERT INTO app_user (id, email, canonical_name) VALUES (@id, @email, 'Seeded User')", connection);
        insert.Parameters.AddWithValue("id", id);
        insert.Parameters.AddWithValue("email", $"{id:N}@seed.example.test");
        await insert.ExecuteNonQueryAsync(cancellationToken);
        return id;
    }

    /// <summary>
    /// An active account that signs in with <paramref name="password"/> and belongs to no company — the stored
    /// hash in the <c>{bcrypt}</c> form the sign-in authority reads, at the cheapest cost it accepts.
    /// </summary>
    /// <returns>The account's email address.</returns>
    public async Task<string> SignInUserAsync(string password, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        var email = $"{id:N}@seed.example.test";
        await using var connection = await OpenAsync(cancellationToken);
        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO app_user (id, email, canonical_name, password_hash, status)
            VALUES (@id, @email, 'Seeded Sign-in', @hash, 'ACTIVE')
            """,
            connection);
        insert.Parameters.AddWithValue("id", id);
        insert.Parameters.AddWithValue("email", email);
        insert.Parameters.AddWithValue("hash", "{bcrypt}" + BCrypt.Net.BCrypt.HashPassword(password, workFactor: 4));
        await insert.ExecuteNonQueryAsync(cancellationToken);
        return email;
    }

    private async Task InCompanyAsync(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var company = new NpgsqlCommand(
                         "SELECT set_config('app.current_company', @company, true)", connection, transaction))
        {
            company.Parameters.AddWithValue("company", companyId.ToString("D"));
            await company.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(pooledConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
