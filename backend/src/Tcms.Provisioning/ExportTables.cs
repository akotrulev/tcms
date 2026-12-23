namespace Tcms.Provisioning;

/// <summary>
/// Which tables an export walks, which it leaves out and why, and the refusal when a table is neither. The walked set is
/// derived from the live catalogue, so a company-owned table added later is exported with no change here.
/// </summary>
internal static class ExportTables
{
    private const string CompanyTable = "company";
    private const string AppUserTable = "app_user";

    /// <summary>
    /// Every table here is one of ERD §0.1's instance-level exceptions, or the migrator's journal. Absent on purpose:
    /// <c>company</c> and <c>app_user</c>, walked under filters of their own, and <c>membership_invitation</c>, which has a
    /// <c>company_id</c> and no policy. <c>instance_audit_event</c> could be filtered and is still refused: the trail spans
    /// clients, and correlating it is an operator's job.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Excluded = new SortedDictionary<string, string>(StringComparer.Ordinal)
    {
        ["api_token_lookup"] = ExportExclusion.CredentialOnly,
        ["sso_login_attempt"] = ExportExclusion.CredentialOnly,
        ["upload_link_lookup"] = ExportExclusion.CredentialOnly,
        ["github_hook_lookup"] = ExportExclusion.CredentialOnly,
        ["ai_job_lease"] = ExportExclusion.CredentialOnly,
        ["social_login_attempt"] = ExportExclusion.CredentialOnly,
        ["user_social_identity"] = ExportExclusion.CrossCompany,
        ["instance_setting"] = ExportExclusion.InstanceInfrastructure,
        ["schema_versions"] = ExportExclusion.InstanceInfrastructure,
        ["company_membership_lookup"] = ExportExclusion.InstanceInfrastructure,
        ["identity_provider_lookup"] = ExportExclusion.InstanceInfrastructure,
        ["company_email_domain_lookup"] = ExportExclusion.InstanceInfrastructure,
        ["permission"] = ExportExclusion.InstanceReference,
        ["role"] = ExportExclusion.InstanceReference,
        ["role_permission"] = ExportExclusion.InstanceReference,
        ["instance_role_assignment"] = ExportExclusion.CrossCompany,
        ["instance_audit_event"] = ExportExclusion.CrossCompany,
    };

    /// <summary>The tables to walk, in ordinal order: two archives of one company must be diffable.</summary>
    /// <param name="tables">Every table in <c>public</c>.</param>
    /// <param name="companyOwned">The tables with a <c>company_isolation</c> policy or a <c>company_id</c> column.</param>
    /// <exception cref="ExportRefusedException">A table is neither walked nor excluded. Asked of the database in front of
    /// the export, because a build older than its schema is the case no test can catch.</exception>
    public static IReadOnlyList<string> Walked(IReadOnlyCollection<string> tables, IReadOnlySet<string> companyOwned)
    {
        var candidates = tables.Where(table => !Excluded.ContainsKey(table)).Order(StringComparer.Ordinal).ToList();
        var unclassified = candidates
            .Where(table => table is not (CompanyTable or AppUserTable) && !companyOwned.Contains(table))
            .ToList();
        return unclassified.Count == 0
            ? candidates
            : throw new ExportRefusedException(
                $"These tables are neither walked nor excluded, so an export would silently omit them: {string.Join(", ", unclassified)}. "
                + "Classify each in ExportTables — a company-owned table needs a company_isolation policy, and an instance-level one "
                + "needs an exclusion with a reason.");
    }

    /// <summary>
    /// The statement that reads <paramref name="table"/>'s rows for <c>@company</c> as JSON text less the <c>@dropped</c>
    /// columns. <c>to_jsonb</c> maps no column by hand, so one a later migration adds is exported the day it lands.
    /// </summary>
    /// <param name="keyColumns">The primary key, in order; empty orders by the row itself, which is still deterministic.</param>
    /// <remarks>
    /// <c>app_user</c> has no company: it is exported for this company's members, without whom every <c>created_by</c> is an
    /// unreadable id. Elsewhere the predicate stands beside the policy, and alone for the tables with no policy.
    /// </remarks>
    public static string SelectRowsOf(string table, IReadOnlyList<string> keyColumns)
    {
        var filter = table switch
        {
            AppUserTable => "t.id IN (SELECT m.user_id FROM company_membership m WHERE m.company_id = @company)",
            CompanyTable => "t.id = @company",
            _ => "t.company_id = @company",
        };
        var order = keyColumns.Count == 0 ? "1" : string.Join(", ", keyColumns.Select(column => $"t.{Quoted(column)}"));
        return $"SELECT (to_jsonb(t) - @dropped::text[])::text FROM {Quoted(table)} t WHERE {filter} ORDER BY {order}";
    }

    /// <summary>Quotes a name that came from the catalogue, and refuses one that could not have.</summary>
    /// <exception cref="ArgumentException">Not a lower-case SQL identifier.</exception>
    public static string Quoted(string identifier) =>
        identifier.Length > 0 && identifier.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_')
            ? $"\"{identifier}\""
            : throw new ArgumentException(
                $"Refusing to write '{identifier}' into SQL: it is not an identifier this schema could have produced.", nameof(identifier));
}
