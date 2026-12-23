using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.UnitTests;

/// <summary><c>AddTcmsTracker()</c> adds the sixteen <c>tracker</c> tables of plan 030 §1 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class TrackerRegistrationTests
{
    [Test]
    public async Task Should_MapTheTrackerTables_When_TheModuleIsRegistered()
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(TrackerServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "board", "board_column", "board_column_status", "import_dropped_field", "import_run", "issue",
            "issue_case_suggestion", "issue_comment", "issue_dependency", "issue_doc_link", "issue_fact", "issue_label", "issue_label_assignment", "issue_link", "issue_status",
            "issue_pull_request", "issue_transition", "issue_type", "issue_watcher", "refinement_item", "refinement_proposal", "release", "release_area", "release_check", "release_pack_entry", "stack", "upload_link", "upload_link_lookup",
            "runbook", "runbook_test", "runbook_revision", "runbook_run", "runbook_run_result", "runbook_run_issue", "runbook_run_assumption",
            "release_finding", "release_finding_note",
        }));
    }
}
