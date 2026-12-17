using System.Text.RegularExpressions;

namespace Tcms.Provisioning;

/// <summary>
/// The optional first project of a new company: a whole client product, never a feature area. The key is unique per
/// company and never changes once cases carry it.
/// </summary>
internal sealed partial record FirstProjectRequest
{
    private FirstProjectRequest(string key, string name)
    {
        Key = key;
        Name = name;
    }

    public string Key { get; }

    public string Name { get; }

    /// <exception cref="OperatorUsageException">The key is outside the contract's <c>Project.key</c> pattern.</exception>
    public static FirstProjectRequest Create(string key, string name)
    {
        var trimmed = key.Trim();
        return KeyShape().IsMatch(trimmed)
            ? new FirstProjectRequest(trimmed, name.Trim())
            : throw new OperatorUsageException($"project key must be 2–10 upper-case letters or digits (got '{trimmed}')");
    }

    [GeneratedRegex(@"\A[A-Z0-9]{2,10}\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyShape();
}
