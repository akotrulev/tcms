namespace Tcms.IntegrationTests.Harness;

/// <summary>The run-schedule bodies, member by member (plan 028 Q5): every member written, as the Java tests' maps were.</summary>
public static class ScheduleBodies
{
    /// <summary>Every weekday at 07:00, six-field Spring cron.</summary>
    public const string WeekdayMorning = "0 0 7 * * MON-FRI";

    /// <summary>Every day at 03:00.</summary>
    public const string Nightly = "0 0 3 * * *";

    public const string Sofia = "Europe/Sofia";

    /// <summary>An enabled schedule with no configuration and no assignee.</summary>
    public static CaseBody Schedule(string name, string cronExpression, string zoneId, CaseBody scope) =>
        new CaseBody()
            .With("name", name)
            .With("cronExpression", cronExpression)
            .With("zoneId", zoneId)
            .With("scope", scope)
            .With("configurationId", null)
            .With("assigneeId", null)
            .With("enabled", true);

    /// <summary>A weekday-morning Sofia schedule over one suite, the shape most arms need.</summary>
    public static CaseBody Weekdays(string name, Guid suiteId) => Schedule(name, WeekdayMorning, Sofia, Suites(suiteId));

    /// <summary>A scope naming suites and nothing else; with none it names nothing at all.</summary>
    public static CaseBody Suites(params Guid[] suiteIds) => Scope([], suiteIds, []);

    /// <summary>A scope naming tags and nothing else.</summary>
    public static CaseBody Tags(params string[] tags) => Scope([], [], tags);

    public static CaseBody Scope(IReadOnlyList<Guid> caseIds, IReadOnlyList<Guid> suiteIds, IReadOnlyList<string> tags) =>
        new CaseBody()
            .With("planId", null)
            .With("caseIds", caseIds)
            .With("suiteIds", suiteIds)
            .With("tags", tags);
}
