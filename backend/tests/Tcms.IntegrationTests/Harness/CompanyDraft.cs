using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What <c>provision-company</c> is asked for, as its Java flags (<c>ProvisionCompanyCommand</c>). Built by
/// <see cref="For"/> with a slug of its own per test — the Java classes owned a slug prefix in a shared database; here
/// the prefix names the test and a random tail keeps two runs apart — and an administrator address unique to the slug,
/// because the instance-wide email rule makes a shared address the multi-company case, which has its own test.
/// </summary>
public sealed record CompanyDraft(
    string Slug, string Name, string AdminEmail, string AdminName, string? ProjectKey = null, string? ProjectName = null)
{
    public const string DefaultAdminName = "Ops Person";

    public static CompanyDraft For(string prefix, IIdGenerator ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var slug = $"{prefix}-{ids.NewId().ToString("N")[^12..]}";
        return new CompanyDraft(slug, $"{slug} Ltd", $"ops@{slug}.test", DefaultAdminName);
    }

    public CompanyDraft WithFirstProject(string key, string name) => this with { ProjectKey = key, ProjectName = name };

    /// <summary>The flags, each given only when set — a blank value is passed through, the operator's mistake.</summary>
    public IReadOnlyList<string> Arguments()
    {
        List<string> arguments =
        [
            $"--slug={Slug}",
            $"--name={Name}",
            $"--admin-email={AdminEmail}",
            $"--admin-name={AdminName}",
        ];
        if (ProjectKey is not null)
        {
            arguments.Add($"--project-key={ProjectKey}");
        }

        if (ProjectName is not null)
        {
            arguments.Add($"--project-name={ProjectName}");
        }

        return arguments;
    }
}
