using System.Text.RegularExpressions;
using Tcms.Identity;

namespace Tcms.Provisioning;

/// <summary>
/// What an operator supplies to provision a company, trimmed and checked when it is made. The formats are the database's
/// own (<c>ck_company_slug_format</c>), restated so an operator is told which argument is wrong before a transaction opens.
/// </summary>
public sealed partial record ProvisionCompanyRequest
{
    private ProvisionCompanyRequest(
        string slug, string displayName, string adminEmail, string adminName, FirstProjectRequest? firstProject)
    {
        Slug = slug;
        DisplayName = displayName;
        AdminEmail = adminEmail;
        AdminName = adminName;
        FirstProject = firstProject;
    }

    /// <summary>Immutable after provisioning: it is in every URL and shared link.</summary>
    public string Slug { get; }

    public string DisplayName { get; }

    /// <summary>Unique instance-wide: a person who already has an account is given a second membership, not a second account.</summary>
    public string AdminEmail { get; }

    /// <summary>The name in this company only; the same person may be named differently in another.</summary>
    public string AdminName { get; }

    public FirstProjectRequest? FirstProject { get; }

    /// <exception cref="OperatorUsageException">The slug or the address is malformed, or the address is reserved.</exception>
    public static ProvisionCompanyRequest Create(
        string slug, string displayName, string adminEmail, string adminName, FirstProjectRequest? firstProject)
    {
        var trimmedSlug = slug.Trim();
        if (!SlugShape().IsMatch(trimmedSlug))
        {
            throw new OperatorUsageException(
                $"slug must be lower-case alphanumerics separated by single hyphens (got '{trimmedSlug}'). "
                + "It appears in every URL and is immutable once provisioned.");
        }

        var trimmedEmail = adminEmail.Trim();
        if (!EmailShape().IsMatch(trimmedEmail))
        {
            throw new OperatorUsageException($"admin email is not an address: '{trimmedEmail}'");
        }

        if (string.Equals(trimmedEmail, ServerAgentAccount.Email, StringComparison.OrdinalIgnoreCase))
        {
            throw new OperatorUsageException($"admin email '{trimmedEmail}' is reserved by the system.");
        }

        return new ProvisionCompanyRequest(trimmedSlug, displayName.Trim(), trimmedEmail, adminName.Trim(), firstProject);
    }

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex SlugShape();

    /// <summary>Permissive on purpose: the real verification is that the invitation is received.</summary>
    [GeneratedRegex(@"\A[^@\s]+@[^@\s.]+\.[^@\s]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex EmailShape();
}
