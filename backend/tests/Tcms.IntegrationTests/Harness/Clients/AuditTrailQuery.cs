using System.Globalization;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>The audit trail's filters; an unset one is not sent.</summary>
public sealed record AuditTrailQuery(int? Page = null, int? Size = null, Guid? ProjectId = null, string? Action = null)
{
    public static AuditTrailQuery None { get; } = new();

    internal IEnumerable<(string Name, string Value)> Parameters()
    {
        if (Page is { } page)
        {
            yield return ("page", page.ToString(CultureInfo.InvariantCulture));
        }

        if (Size is { } size)
        {
            yield return ("size", size.ToString(CultureInfo.InvariantCulture));
        }

        if (ProjectId is { } project)
        {
            yield return ("projectId", project.ToString("D"));
        }

        if (Action is { } action)
        {
            yield return ("action", action);
        }
    }
}
