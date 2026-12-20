using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Time;

/// <summary>
/// <c>PATCH /timesheets/entries/{entryId}</c> and the refusals of a write, which no Java test drives (plan 032 B3): the Java
/// <c>TimeEntryService</c>, held against both backends.
/// </summary>
[TestFixture]
public sealed class TimeEntryWriteTests : ApiTest
{
    private static readonly DateOnly Day = new(2026, 9, 7);

    private TimesheetClient dana = null!;
    private TimesheetClient sam = null!;
    private TimesheetClient paula = null!;
    private TimesheetClient vera = null!;
    private TimeRollupClient rollups = null!;
    private TimesheetClient otto = null!;
    private TimeRollupClient ottoRollups = null!;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var storefront = await Seed.TrackerProjectAsync(company, "AMD", "Amend Project", Cancellation);
        var other = await Seed.TrackerProjectAsync(company, "FAR", "Far Project", Cancellation);
        var engineer = await Seed.TrackerMemberAsync(company, "Dana Engineer", RoleIds.Member, [storefront], Cancellation);
        var colleague = await Seed.TrackerMemberAsync(company, "Sam Engineer", RoleIds.Member, [storefront], Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [storefront], Cancellation);
        var reader = await Seed.TrackerMemberAsync(company, "Vera Reader", RoleIds.AutomationService, [storefront], Cancellation); // 034: was Viewer. Automation Service: the only project grant left that sees the project and logs no time.
        var outsider = await Seed.TrackerMemberAsync(company, "Otto Outsider", RoleIds.Member, [other], Cancellation);
        await Seed.TimeIssueFactAsync(
            company, storefront, new TimeIssueRow("AMD-9", "Checkout epic") { TypeLevel = "EPIC" }, Cancellation);
        await Seed.TimeIssueFactAsync(company, storefront, new TimeIssueRow("AMD-1", "Guest checkout"), Cancellation);
        await Seed.TimeIssueFactAsync(company, storefront, new TimeIssueRow("AMD-2", "Saved cards"), Cancellation);
        await Seed.TimeIssueFactAsync(company, other, new TimeIssueRow("FAR-1", "Not Dana's"), Cancellation);
        var danaToken = await IssuedSessionAsync(engineer, company);
        dana = Api.Timesheets(danaToken);
        rollups = Api.TimeRollups(danaToken);
        sam = Api.Timesheets(await IssuedSessionAsync(colleague, company));
        paula = Api.Timesheets(await IssuedSessionAsync(manager, company));
        vera = Api.Timesheets(await IssuedSessionAsync(reader, company));
        var ottoToken = await IssuedSessionAsync(outsider, company);
        otto = Api.Timesheets(ottoToken);
        ottoRollups = Api.TimeRollups(ottoToken);
    }

    [Test]
    public async Task Should_ReplaceEveryField_When_TheOwnerAmendsTheirEntry()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);

        var amended = await dana.AmendAsync(
            logged.Id, TimeEntryBodies.Issue("AMD-1", new DateOnly(2026, 9, 8), 2.5, "  card form  "), Cancellation);

        var stored = await dana.GetAsync(logged.PeriodId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(amended.Id, Is.EqualTo(logged.Id));
            Assert.That(amended.SubjectType, Is.EqualTo(TimeSubjectType.ISSUE));
            Assert.That(amended.Subject?.IssueKey, Is.EqualTo("AMD-1"));
            Assert.That(amended.Subject?.ProjectName, Is.EqualTo("Amend Project"));
            Assert.That(amended.Subject?.TypeLevel, Is.EqualTo(SubjectTypeLevel.STORY));
            Assert.That(CalendarDay.On(amended.SpentOn), Is.EqualTo(new DateOnly(2026, 9, 8)));
            Assert.That(amended.Note, Is.EqualTo("card form"));
            Assert.That(stored.Entries.Select(entry => entry.Hours), Is.EqualTo(new[] { 2.5 }));
        });
    }

    [Test]
    public async Task Should_MoveTheHoursBetweenIssues_When_AnEntryIsRepointed()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Issue("AMD-1", Day, 3.0), Cancellation);

        await dana.AmendAsync(logged.Id, TimeEntryBodies.Issue("AMD-2", Day, 5.0), Cancellation);

        var rows = await rollups.IssuesAsync(["AMD-1", "AMD-2"], Cancellation);
        Assert.That(
            rows.Select(row => (row.IssueKey, row.PendingHours)),
            Is.EqualTo(new[] { ("AMD-1", 0.0), ("AMD-2", 5.0) }));
    }

    [Test]
    public async Task Should_SplitTheKeys_When_OneParameterNamesTwo()
    {
        await dana.LogAsync(TimeEntryBodies.Issue("AMD-2", Day, 5.0), Cancellation);

        var rows = await rollups.IssuesAsync(["AMD-1,AMD-2"], Cancellation);

        Assert.That(rows.Select(row => row.IssueKey), Is.EqualTo(new[] { "AMD-1", "AMD-2" }));
    }

    [Test]
    public async Task Should_StoreTwoPlacesRoundingUpTheMidpoint_When_TheHoursCarryThree()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 1.005), Cancellation);

        Assert.That(logged.Hours, Is.EqualTo(1.01));
    }

    [Test]
    public async Task Should_FileAnErrorUnderSpentOn_When_TheDateLeavesThePeriod()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);

        var refused = await dana.AmendRawAsync(logged.Id, TimeEntryBodies.Meeting(new DateOnly(2026, 9, 16), 4.0), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.FieldErrors(refused, "spentOn"),
            Is.EqualTo(new[]
            {
                "That date is in a different period. Delete this entry and log it again on the day it belongs to — a period is "
                + "approved whole, so an hour cannot move between two of them.",
            }));
    }

    [Test]
    public async Task Should_FileAnErrorUnderIssueKey_When_TheKeyNamesNoIssue()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);

        var refused = await dana.AmendRawAsync(logged.Id, TimeEntryBodies.Issue("AMD-404", Day, 4.0), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.FieldErrors(refused, "issueKey"),
            Is.EqualTo(new[] { "No issue in this company has the key AMD-404." }));
    }

    [Test]
    public async Task Should_RefuseTheMove_When_TheCallerCannotLogAgainstTheTargetProject()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);

        var refused = await dana.AmendRawAsync(logged.Id, TimeEntryBodies.Issue("FAR-1", Day, 4.0), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.FieldErrors(refused, "issueKey"),
            Is.EqualTo(new[]
            {
                "You cannot log time against that project. An amend can move an entry between issues, but not onto a project you "
                + "have no time:log grant on.",
            }));
    }

    [Test]
    public async Task Should_AnswerAConflict_When_TheAmendedPeriodIsSubmitted()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var amend = await dana.AmendRawAsync(logged.Id, TimeEntryBodies.Meeting(Day, 1.0), Cancellation);
        var delete = await dana.DeleteEntryRawAsync(logged.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(amend.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), amend.Content);
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), delete.Content);
        });
    }

    [TestCase("AMD-1")]
    [TestCase(null)]
    public async Task Should_AmendSomebodyElsesEntry_When_TheCallerHoldsTimeEdit(string? issueKey)
    {
        var logged = await dana.LogAsync(Entry(issueKey, 4.0), Cancellation);

        var amended = await paula.AmendAsync(logged.Id, Entry(issueKey, 6.0), Cancellation);

        Assert.That(amended.Hours, Is.EqualTo(6.0));
    }

    [TestCase("AMD-1")]
    [TestCase(null)]
    public async Task Should_RefuseSomebodyElsesEntry_When_TheCallerHoldsOnlyTimeLog(string? issueKey)
    {
        var logged = await dana.LogAsync(Entry(issueKey, 4.0), Cancellation);

        var amend = await sam.AmendRawAsync(logged.Id, Entry(issueKey, 6.0), Cancellation);
        var delete = await sam.DeleteEntryRawAsync(logged.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(amend.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), amend.Content);
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), delete.Content);
            Assert.That(ApiClient.Deserialize<Problem>(amend).Detail, Is.EqualTo("You do not have permission to amend this entry."));
        });
    }

    [Test]
    public async Task Should_AnswerNotFound_When_NoEntryHasTheId()
    {
        var response = await dana.AmendRawAsync(Guid.Empty, TimeEntryBodies.Meeting(Day, 1.0), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheLoggedIssueIsOnAProjectTheCallerCannotSee()
    {
        var response = await dana.LogRawAsync(TimeEntryBodies.Issue("FAR-1", Day, 1.0), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [TestCase("AMD-1")]
    [TestCase(null)]
    public async Task Should_RefuseTheLog_When_TheCallerCanSeeTheProjectAndHoldsNoTimeLog(string? issueKey)
    {
        var refused = await vera.LogRawAsync(Entry(issueKey, 1.0), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo("You do not have permission to log time against this project."));
    }

    [Test]
    public async Task Should_FileAnErrorUnderHours_When_TheAmendedHoursAreOutOfRange()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);

        var refused = await dana.AmendRawAsync(logged.Id, TimeEntryBodies.Meeting(Day, 25.0), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "hours" }));
    }

    [TestCase(0)]
    [TestCase(201)]
    public async Task Should_RefuseTheRead_When_NoKeyOrTooManyAreAsked(int keys)
    {
        var response = await rollups.IssuesRawAsync(
            [.. Enumerable.Range(0, keys).Select(number => $"AMD-{number}")], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheCallerCannotSeeTheEntrysProject()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Issue("AMD-1", Day, 2.0), Cancellation);

        var amend = await otto.AmendRawAsync(logged.Id, TimeEntryBodies.Issue("AMD-1", Day, 3.0), Cancellation);
        var delete = await otto.DeleteEntryRawAsync(logged.Id, Cancellation);
        var epic = await ottoRollups.EpicRawAsync("AMD-9", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(amend.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), amend.Content);
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), delete.Content);
            Assert.That(epic.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), epic.Content);
        });
    }

    private static TimeEntryInput Entry(string? issueKey, double hours) =>
        issueKey is null ? TimeEntryBodies.Meeting(Day, hours) : TimeEntryBodies.Issue(issueKey, Day, hours);
}
