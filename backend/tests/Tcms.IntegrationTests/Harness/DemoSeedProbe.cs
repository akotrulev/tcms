using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads what <c>seed-demo-data</c> left in its two companies, as the superuser (plan 033 D17), each fact as one line of
/// text in a fixed order. The two slugs are the only companies it looks at: the database is shared with other fixtures.
/// </summary>
public sealed class DemoSeedProbe(string superuserConnectionString)
{
    private const string Project = "JOIN project p ON p.id = x.project_id JOIN company c ON c.id = x.company_id";

    /// <summary>
    /// Written by something other than a seed run's own content: the server delivers notifications on its own schedule, and
    /// provisioning records every call in the instance's audit trail, a repeat included.
    /// </summary>
    private static readonly IReadOnlyList<string> NotContent = ["notification_delivery", "instance_audit_event"];

    public Task<IReadOnlyList<string>> CompaniesAsync(CancellationToken cancellationToken) =>
        LinesAsync(
            "SELECT slug || ' | ' || display_name FROM company WHERE slug IN ('northwind', 'vertex') ORDER BY slug",
            cancellationToken);

    /// <summary>Each company's four module switches: time, staffing, clients, billing.</summary>
    public Task<IReadOnlyList<string>> ModuleSwitchesAsync(CancellationToken cancellationToken) =>
        LinesAsync(
            """
            SELECT concat_ws(',', slug, time_enabled, staffing_enabled, clients_enabled, billing_enabled)
              FROM company WHERE slug IN ('northwind', 'vertex') ORDER BY slug
            """,
            cancellationToken);

    /// <summary>Every fact about one company, read in one go so a later <c>--force</c> cannot change what a test sees.</summary>
    public async Task<DemoCompanyCensus> CensusAsync(string slug, CancellationToken cancellationToken) =>
        new()
        {
            People = await CompanyLinesAsync(
                """
                SELECT u.email FROM company_membership x
                  JOIN app_user u ON u.id = x.user_id JOIN company c ON c.id = x.company_id
                 WHERE c.slug = @slug AND x.status = 'ACTIVE' AND u.status = 'ACTIVE' AND u.password_hash IS NOT NULL
                 ORDER BY u.email COLLATE "C"
                """,
                slug,
                cancellationToken),
            Grants = await CompanyLinesAsync(
                """
                SELECT u.email || ' | ' || r.name || ' | ' || coalesce(p.key, '*') FROM role_assignment x
                  JOIN role r ON r.id = x.role_id JOIN app_user u ON u.id = x.user_id
                  JOIN company c ON c.id = x.company_id LEFT JOIN project p ON p.id = x.project_id
                 WHERE c.slug = @slug AND r.name <> 'Company Member'
                 ORDER BY u.email COLLATE "C", p.key COLLATE "C"
                """,
                slug,
                cancellationToken),
            Projects = await CompanyLinesAsync(
                """
                SELECT x.key || ' | ' || x.name || CASE WHEN x.archived_at IS NULL THEN '' ELSE ' | archived' END
                  FROM project x JOIN company c ON c.id = x.company_id WHERE c.slug = @slug ORDER BY x.key COLLATE "C"
                """,
                slug,
                cancellationToken),
            SuitesAndCases = await CompanyLinesAsync(
                """
                SELECT x.key || ' suites=' || (SELECT count(*) FROM suite s WHERE s.project_id = x.id AND s.deleted_at IS NULL)
                       || ' cases=' || (SELECT count(*) FROM test_case t WHERE t.project_id = x.id AND t.deleted_at IS NULL)
                  FROM project x JOIN company c ON c.id = x.company_id WHERE c.slug = @slug ORDER BY x.key COLLATE "C"
                """,
                slug,
                cancellationToken),
            Lifecycle = await CompanyLinesAsync(
                $"""
                SELECT p.key || ' ' || x.lifecycle_status || '=' || count(*) FROM test_case x {Project}
                 WHERE c.slug = @slug GROUP BY p.key, x.lifecycle_status ORDER BY p.key COLLATE "C", x.lifecycle_status COLLATE "C"
                """,
                slug,
                cancellationToken),
            Runs = await CompanyLinesAsync(
                $"""
                SELECT p.key || ' | ' || x.name || ' | ' || x.status || ' | executions=' || count(e.id) || ' results=' || count(e.executed_at)
                  FROM test_run x {Project} LEFT JOIN test_execution e ON e.run_id = x.id
                 WHERE c.slug = @slug GROUP BY x.id, p.key ORDER BY p.key COLLATE "C", x.name COLLATE "C"
                """,
                slug,
                cancellationToken),
            Plans = await CompanyLinesAsync(
                $"""
                SELECT p.key || ' | ' || x.name || ' | ' || x.status FROM test_plan x {Project}
                 WHERE c.slug = @slug ORDER BY p.key COLLATE "C", x.name COLLATE "C"
                """,
                slug,
                cancellationToken),
            DocPages = await CompanyLinesAsync(
                $"""
                SELECT p.key || ' | ' || x.title || ' | ' || x.status FROM doc_page x {Project}
                 WHERE c.slug = @slug ORDER BY p.key COLLATE "C", x.title COLLATE "C"
                """,
                slug,
                cancellationToken),
            Issues = await CompanyLinesAsync(
                $"""
                SELECT p.key || ' | ' || x.title || ' | ' || s.name || CASE WHEN x.agent_eligible THEN ' | agent' ELSE '' END
                  FROM issue x {Project} JOIN issue_status s ON s.id = x.status_id
                 WHERE c.slug = @slug ORDER BY p.key COLLATE "C", x.title COLLATE "C"
                """,
                slug,
                cancellationToken),
            Teams = await CompanyLinesAsync(
                """
                SELECT x.name || ' | under ' || coalesce(parent.name, '-') || ' | members='
                       || (SELECT count(*) FROM team_membership m WHERE m.team_id = x.id)
                  FROM team x JOIN company c ON c.id = x.company_id LEFT JOIN team parent ON parent.id = x.parent_team_id
                 WHERE c.slug = @slug ORDER BY x.name COLLATE "C"
                """,
                slug,
                cancellationToken),
            Clients = await CompanyLinesAsync(
                """
                SELECT x.name || ' | projects=' || coalesce((SELECT string_agg(p.key, ',' ORDER BY p.key) FROM project p WHERE p.client_id = x.id), '-')
                       || ' | contacts=' || (SELECT count(*) FROM client_contact k WHERE k.client_id = x.id)
                       || ' | card=' || coalesce((SELECT r.currency || ' rungs=' || count(n.id) FROM rate_card r
                                                    JOIN rate_card_entry n ON n.rate_card_id = r.id
                                                   WHERE r.client_id = x.id GROUP BY r.id), '-')
                  FROM client x JOIN company c ON c.id = x.company_id WHERE c.slug = @slug ORDER BY x.name COLLATE "C"
                """,
                slug,
                cancellationToken),
            BudgetsAndExpenses = await CompanyLinesAsync(
                $"""
                SELECT line FROM (
                    SELECT p.key || ' budget ' || x.basis || ' ' || x.amount || coalesce(' ' || x.currency, '') AS line, c.slug FROM budget x {Project}
                    UNION ALL
                    SELECT p.key || ' expense ' || x.amount || ' ' || x.currency, c.slug FROM expense x {Project}
                ) rows WHERE slug = @slug ORDER BY line COLLATE "C"
                """,
                slug,
                cancellationToken),
            Invoices = await CompanyLinesAsync(
                """
                SELECT k.name || ' | ' || x.status || ' | ' || x.currency || ' | total=' || coalesce(x.total_amount::text, '-')
                       || ' | lines=' || (SELECT count(*) FROM invoice_line l WHERE l.invoice_id = x.id)
                  FROM invoice x JOIN client k ON k.id = x.client_id JOIN company c ON c.id = x.company_id
                 WHERE c.slug = @slug ORDER BY k.name COLLATE "C"
                """,
                slug,
                cancellationToken),
            Time = await CompanyLinesAsync(
                """
                SELECT w.state || ' entries=' || count(*) || ' hours=' || sum(x.hours) FROM time_entry x
                  JOIN timesheet_period w ON w.id = x.period_id JOIN company c ON c.id = x.company_id
                 WHERE c.slug = @slug GROUP BY w.state ORDER BY w.state COLLATE "C"
                """,
                slug,
                cancellationToken),
            Staffing = await TallyAsync(
                slug, cancellationToken, "person_profile", "skill", "allocation", "absence"),
            Catalogue = await TallyAsync(
                slug,
                cancellationToken,
                "condition",
                "ai_proposal",
                "run_schedule",
                "ingestion_job",
                "evidence",
                "defect_link",
                "artifact",
                "report_job",
                "notification_channel",
                "api_token"),
        };

    /// <summary>
    /// How many rows each company-owned table holds for the two companies, and how many demo accounts exist. The table list
    /// comes from <c>information_schema</c>, so a table a later migration adds is counted.
    /// </summary>
    public async Task<IReadOnlyList<string>> RowCountsAsync(CancellationToken cancellationToken)
    {
        var tables = await LinesAsync(
            """
            SELECT table_name::text FROM information_schema.columns
             WHERE table_schema = 'public' AND column_name = 'company_id' ORDER BY table_name
            """,
            cancellationToken);
        Assert.That(tables, Has.Count.GreaterThan(50), "information_schema stopped finding the company-owned tables");

        var counts = new List<string>();
        foreach (var table in tables.Except(NotContent, StringComparer.Ordinal))
        {
            counts.AddRange(await LinesAsync(
                $"""
                SELECT '{table}=' || count(*) FROM "{table}"
                 WHERE company_id IN (SELECT id FROM company WHERE slug IN ('northwind', 'vertex'))
                """,
                cancellationToken));
        }

        counts.AddRange(await LinesAsync(
            "SELECT 'app_user=' || count(*) FROM app_user WHERE email LIKE '%@northwind.test' OR email LIKE '%@vertex.test'",
            cancellationToken));
        return counts;
    }

    private async Task<IReadOnlyList<string>> TallyAsync(string slug, CancellationToken cancellationToken, params string[] tables)
    {
        var tally = new List<string>();
        foreach (var table in tables)
        {
            tally.AddRange(await CompanyLinesAsync(
                $"""SELECT '{table}=' || count(*) FROM "{table}" x JOIN company c ON c.id = x.company_id WHERE c.slug = @slug""",
                slug,
                cancellationToken));
        }

        return tally;
    }

    private Task<IReadOnlyList<string>> CompanyLinesAsync(string sql, string slug, CancellationToken cancellationToken) =>
        LinesAsync(sql, cancellationToken, new NpgsqlParameter("slug", slug));

    private async Task<IReadOnlyList<string>> LinesAsync(
        string sql, CancellationToken cancellationToken, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(superuserConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        var lines = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            lines.Add(reader.GetString(0));
        }

        return lines;
    }
}
