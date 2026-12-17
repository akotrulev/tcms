using NpgsqlTypes;
using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Condition.Behaviour.cs.
namespace Tcms.Repository.Persistence;

public sealed partial class Condition : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Condition()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Title { get; private set; }

    public string Type { get; private set; }

    public string Body { get; private set; }

    public string? Parameters { get; private set; }

    /// <summary>
    /// Denormalized. Drives typeahead ranking (plan §6h) and the pre-edit impact warning (§6f).
    /// </summary>
    public int UsageCount { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// title A + body B. The &apos;[&quot;string&quot;]&apos; filter makes jsonb_to_tsvector index string leaves only — without it the JSON keys (&quot;action&quot;, &quot;expected&quot;) become search terms and match everything.
    /// </summary>
    public NpgsqlTsVector? SearchVector { get; private set; }

    /// <summary>
    /// &quot;bg:&quot; plus the first 16 hex of SHA-256 over one normalised Background step (keyword + text + block lines, whitespace collapsed, \n line endings). A TEXT HASH, NOT A POSITIONAL KEY, and that is the whole design: a reordered or partly rewritten Background re-mints nothing, and the same step text in two feature files is ONE library entry for the project. Non-null also means &quot;the import owns this entry&quot; — a re-import may replace the PRE attachments whose condition has one, and may never touch a human-attached PRE or any POST.
    /// </summary>
    public string? ImportedKey { get; private set; }
}
