namespace Tcms.Repository.Health;

/// <summary>What asked for a recompute: the metric's <c>trigger</c> tag.</summary>
public enum HealthTrigger
{
    /// <summary>The hourly job (<see cref="CaseHealthJob"/>).</summary>
    Schedule,

    /// <summary>An <c>execution.results_changed</c> event.</summary>
    ResultsChanged,

    /// <summary>A <c>documentation.links_changed</c> event.</summary>
    LinksChanged,
}

internal static class HealthTriggers
{
    public static string Tag(this HealthTrigger trigger) => trigger switch
    {
        HealthTrigger.Schedule => "schedule",
        HealthTrigger.ResultsChanged => "results_changed",
        HealthTrigger.LinksChanged => "links_changed",
        _ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "Not a recompute trigger."),
    };
}
