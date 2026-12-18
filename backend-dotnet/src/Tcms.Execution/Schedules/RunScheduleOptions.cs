namespace Tcms.Execution.Schedules;

/// <summary><c>Tcms:RunSchedule</c> — the Java <c>tcms.run-schedule</c>.</summary>
internal sealed class RunScheduleOptions
{
    public const string SectionName = "Tcms:RunSchedule";

    /// <summary>Whether this instance fires due schedules. Read when the job starts (plan 028 D16).</summary>
    public bool Enabled { get; set; } = true;
}
