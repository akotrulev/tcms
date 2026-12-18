using Tcms.Execution.Ingestion;

namespace Tcms.Execution.Mappings;

/// <summary>A confirmation's test name, normalised as the matcher normalises a report's. The messages are the Java's.</summary>
internal static class AutomationMappingEdit
{
    /// <summary>The column is unbounded and uniquely indexed; this is its only writer.</summary>
    public const int MaxTestName = 500;

    /// <param name="liveCase">Whether <c>caseId</c> names a live case of this project.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Refusals(AutomationMappingBody body, bool liveCase)
    {
        var errors = new FieldErrors();
        var normalized = NameOf(body);
        if (normalized.Length == 0)
        {
            errors.Add("testName", "Name the test this mapping is for.");
        }
        else if (normalized.Length > MaxTestName)
        {
            errors.Add("testName", $"That test name is longer than {MaxTestName} characters.");
        }

        if (body.CaseId is null)
        {
            errors.Add("caseId", "Choose the case this test verifies.");
        }
        else if (!liveCase)
        {
            errors.Add("caseId", "That case is not one of this project's.");
        }

        return errors.ToDictionary();
    }

    public static string NameOf(AutomationMappingBody body) =>
        body.TestName is { } name ? IngestedResult.Normalize(name) : string.Empty;
}
