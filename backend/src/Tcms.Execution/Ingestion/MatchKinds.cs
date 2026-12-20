namespace Tcms.Execution.Ingestion;

/// <summary>The rung of the matching ladder a result came in on, as the job's payload stores it.</summary>
internal static class MatchKinds
{
    public const string AutomationKey = "AUTOMATION_KEY";
    public const string DisplayKey = "DISPLAY_KEY";
    public const string LearnedMapping = "LEARNED_MAPPING";
    public const string Unmatched = "UNMATCHED";
}
