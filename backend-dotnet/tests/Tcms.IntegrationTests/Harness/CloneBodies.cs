using System.Text.Json;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The bodies of <c>POST /cases/{caseId}/clone</c> the clone tests send (plan 027 Q4): a title, a title and a suite, and the two that name no usable title.</summary>
public static class CloneBodies
{
    public static string Titled(string title) => JsonSerializer.Serialize(new { title });

    public static string Into(string title, Guid suiteId) => JsonSerializer.Serialize(new { title, suiteId });

    public static string Empty() => "{}";
}
