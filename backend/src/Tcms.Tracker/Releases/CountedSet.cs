using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// What a release counts, one predicate for readiness and the release's figures: every non-epic issue whose <c>release_id</c> is the
/// release and whose parent is not in the same release, so a story and its own tasks count once. Scope is the rows, done is the
/// ones in the release (<c>release_included_at</c>). The burn-up reads the same text over <c>issue_fact</c>
/// (<c>Tcms.Reporting.Analytics.DeliveryFacts</c>); <c>CountedSetMirrorsTheBurnUpTests</c> holds the two marked regions equal
/// (plan 036 D11).
/// </summary>
internal static class CountedSet
{
    // ---- BEGIN SHARED COUNTED SET ----
    internal const string Predicate = """
        FROM issue_row c
        LEFT JOIN issue_row p
               ON p.id = c.parent_id AND p.release_id = c.release_id AND p.deleted_at IS NULL
        WHERE c.project_id = @project
          AND c.release_id = @release
          AND c.deleted_at IS NULL
          AND NOT c.is_epic
          AND p.id IS NULL
        """;
    // ---- END SHARED COUNTED SET ----

    /// <summary>The live issue with its type, status and the two stamps; <c>issue_fact</c> is where the assignment time is kept.</summary>
    private const string Rows = """
        WITH issue_row AS NOT MATERIALIZED (
            SELECT i.id, i.project_id, i.release_id, i.parent_id, i.deleted_at, i.release_included_at,
                   i.issue_key, i.title, i.key_seq, i.estimate_hours, i.start_date, i.target_date,
                   t.id AS type_id, t.name AS type_name, t.level AS type_level, t.counts_toward_completion,
                   s.id AS status_id, s.name AS status_name, s.kind AS status_kind, s."position" AS status_position, s.role,
                   f.release_assigned_at,
                   t.level = 'EPIC' AS is_epic
              FROM issue        i
              JOIN issue_type   t ON t.id = i.type_id
              JOIN issue_status s ON s.id = i.status_id
              LEFT JOIN issue_fact f ON f.issue_id = i.id)
        """;

    /// <summary>The shared predicate asked of several releases at once: the one change is <c>= ANY</c>.</summary>
    private static readonly string OfReleases =
        Predicate.Replace("c.release_id = @release", "c.release_id = ANY(@releases)", StringComparison.Ordinal);

    private const string ScopeSelect = """
        SELECT c.release_id AS "ReleaseId", c.id AS "Id", c.issue_key AS "Key", c.title AS "Title",
               c.type_id AS "TypeId", c.type_name AS "TypeName", c.type_level AS "Level",
               c.counts_toward_completion AS "CountsTowardCompletion",
               c.status_id AS "StatusId", c.status_name AS "StatusName", c.status_kind AS "Kind", c.status_position AS "Position",
               c.role AS "Role",
               c.estimate_hours AS "EstimateHours", c.start_date AS "StartDate", c.target_date AS "TargetDate",
               c.release_included_at IS NOT NULL AS "Included", c.release_assigned_at AS "AssignedAt"
        """;

    private const string CountSelect = """
        SELECT c.release_id AS "ReleaseId",
               count(*) FILTER (WHERE c.release_included_at IS NULL) AS "Targeting",
               count(*) FILTER (WHERE c.release_included_at IS NOT NULL) AS "Included"
        """;

    private static readonly string ScopeSql =
        Rows + "\n" + ScopeSelect + "\n" + OfReleases + "\n ORDER BY c.status_position, c.key_seq";

    private static readonly string CountSql = Rows + "\n" + CountSelect + "\n" + OfReleases + "\n GROUP BY c.release_id";

    /// <summary>
    /// Only the issues <em>in</em> a release, so the parent rule is asked of them alone: a task that is in while its story only
    /// targets is counted on its own (plan 041 D14).
    /// </summary>
    private static readonly string InSql = """
        WITH issue_row AS NOT MATERIALIZED (
            SELECT i.id, i.project_id, i.release_id, i.parent_id, i.deleted_at, t.level = 'EPIC' AS is_epic
              FROM issue        i
              JOIN issue_type   t ON t.id = i.type_id
             WHERE i.release_included_at IS NOT NULL)
        SELECT c.release_id AS "ReleaseId", c.id AS "Id"
        """ + "\n" + OfReleases;

    /// <summary>The ids of the issues a release holds for testing: the counted set of those in it.</summary>
    public static async Task<IReadOnlyList<Guid>> InReleaseIdsAsync(
        this TcmsDbContext db, ReleaseRow release, CancellationToken cancellationToken) =>
        (await db.InReleaseIdsAsync([release], cancellationToken))[release.Id].ToList();

    /// <summary><see cref="InReleaseIdsAsync(TcmsDbContext, ReleaseRow, CancellationToken)"/> of each release, by release id.</summary>
    public static async Task<ILookup<Guid, Guid>> InReleaseIdsAsync(
        this TcmsDbContext db, IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken) =>
        (await db.OfReleasesAsync<InReleaseRow>(InSql, releases, cancellationToken)).ToLookup(row => row.ReleaseId, row => row.Id);

    /// <summary>The counted rows of a release, in workflow order, which is the order somebody works down the blockers.</summary>
    public static async Task<IReadOnlyList<ScopeRow>> RowsOfAsync(
        this TcmsDbContext db, ReleaseRow release, CancellationToken cancellationToken) =>
        (await db.RowsOfAsync([release], cancellationToken))[release.Id].ToList();

    /// <summary>The counted rows of each release, by release id, each release's in workflow order.</summary>
    public static async Task<ILookup<Guid, ScopeRow>> RowsOfAsync(
        this TcmsDbContext db, IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken) =>
        (await db.OfReleasesAsync<ScopeRow>(ScopeSql, releases, cancellationToken)).ToLookup(row => row.ReleaseId);

    /// <summary>How many counted issues only target the release, and how many are in it.</summary>
    public static async Task<ReleaseCounts> CountsOfAsync(
        this TcmsDbContext db, ReleaseRow release, CancellationToken cancellationToken) =>
        (await db.CountsOfAsync([release], cancellationToken))[release.Id];

    /// <summary>The counts of every release asked for, by release id; zeros for one that counts nothing.</summary>
    public static async Task<IReadOnlyDictionary<Guid, ReleaseCounts>> CountsOfAsync(
        this TcmsDbContext db, IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken)
    {
        var found = (await db.OfReleasesAsync<ReleaseCounts>(CountSql, releases, cancellationToken))
            .ToDictionary(counts => counts.ReleaseId);
        return releases.ToDictionary(
            release => release.Id,
            release => found.GetValueOrDefault(release.Id) ?? new ReleaseCounts(release.Id, 0, 0));
    }

    /// <summary>One statement for all of <paramref name="releases"/>, which are of one project; none for no release.</summary>
    private static async Task<IReadOnlyList<T>> OfReleasesAsync<T>(
        this TcmsDbContext db, string sql, IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken)
    {
        if (releases.Count == 0)
        {
            return [];
        }

        object[] parameters =
        [
            new NpgsqlParameter<Guid>("project", releases.Select(release => release.ProjectId).Distinct().Single()),
            new NpgsqlParameter<Guid[]>("releases", [.. releases.Select(release => release.Id)]),
        ];
        return await db.Database.SqlQueryRaw<T>(sql, parameters).ToListAsync(cancellationToken);
    }

    private sealed record InReleaseRow(Guid ReleaseId, Guid Id);
}

/// <summary>A release's counted issues by whether they are in it.</summary>
internal sealed record ReleaseCounts(Guid ReleaseId, long Targeting, long Included);
