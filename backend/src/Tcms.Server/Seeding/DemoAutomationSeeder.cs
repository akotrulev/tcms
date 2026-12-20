using System.Globalization;
using System.Text;
using Tcms.Execution.Ingestion;
using Tcms.Execution.Schedules;
using Tcms.Http.Contract;

namespace Tcms.Server.Seeding;

/// <summary>
/// The full project's CI-shaped run and its nightly schedule (the Java <c>DemoExecutionSeeder</c>'s <c>seedIngestion</c> and
/// <c>seedSchedule</c>).
/// </summary>
public sealed partial class DemoAutomationSeeder(
    IDemoStore store,
    IIngestionService ingestion,
    IRunScheduleService schedules,
    ILogger<DemoAutomationSeeder> logger)
{
    /// <summary>A JUnit report posted as CI posts it, the only way an ingestion job and an ingested run come to exist.</summary>
    public async Task IngestAsync(
        DemoCast cast,
        Guid projectId,
        Guid configurationId,
        IReadOnlyList<TestCase> cases,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(report);
        var keys = cases.Select(view => view.AutomationKey).Where(key => !string.IsNullOrWhiteSpace(key)).ToList();
        if (keys.Count == 0)
        {
            return;
        }

        store.Forget();
        var outcome = await ingestion.IngestAsync(
            cast.Engineer,
            projectId,
            new IngestionBody(
                "JUNIT", ReportOf(keys), null, "CI — nightly automation", configurationId, "2026.8.0", null, "1844", "9f2c1ab", "main"),
            DemoIdempotency.Key(projectId, "ingestion", "nightly"),
            cancellationToken);
        if (outcome is IngestionWrite.Ingested)
        {
            report.Line(label, "one CI-ingested run and its ingestion job");
            return;
        }

        var refusal = $"ingestion was refused: {outcome.GetType().Name}";
        LogRefused(refusal);
        report.Refusal(DemoElement.Ingestion, refusal);
    }

    /// <summary>One schedule, so the run schedule screen is not an empty state.</summary>
    public async Task ScheduleAsync(
        DemoCast cast,
        Guid projectId,
        Guid configurationId,
        OrderedDictionary<string, Guid> suiteIds,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(suiteIds);
        ArgumentNullException.ThrowIfNull(report);
        if (suiteIds.Count == 0)
        {
            return;
        }

        store.Forget();
        var outcome = await schedules.CreateAsync(
            cast.Lead,
            projectId,
            new RunScheduleBody(
                "Nightly smoke",
                "0 30 2 * * *",
                "Europe/Sofia",
                new RunScheduleScopeBody(null, [], [suiteIds.GetAt(0).Value], []),
                configurationId,
                cast.Engineer,
                true),
            cancellationToken);
        if (outcome is RunScheduleWrite.Created)
        {
            report.Line(label, "a nightly run schedule");
        }
    }

    /// <summary>One passing case per key, but the second fails and the third is skipped.</summary>
    private static string ReportOf(List<string?> keys)
    {
        var xml = new StringBuilder(
            string.Create(CultureInfo.InvariantCulture, $"<testsuite name=\"nightly\" tests=\"{keys.Count}\">\n"));
        foreach (var (index, key) in keys.Index())
        {
            xml.Append(CultureInfo.InvariantCulture, $"  <testcase name=\"{key}\" time=\"{1.5 + index}\"");
            xml.Append(index switch
            {
                1 => ">\n    <failure message=\"expected 34.00 but was 38.99\"/>\n  </testcase>\n",
                2 => ">\n    <skipped/>\n  </testcase>\n",
                _ => "/>\n",
            });
        }

        return xml.Append("</testsuite>\n").ToString();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo seed: {Refusal}")]
    private partial void LogRefused(string refusal);
}
