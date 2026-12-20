using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// What the ported Java classes leave undriven of capacity and allocations: the approved hours behind utilisation, the gates, the
/// refusals and a successful delete, from the Java <c>StaffingService</c> and <c>AllocationService</c> (plan 032 B4).
/// </summary>
[TestFixture]
public sealed class CapacityAndAllocationTests : ApiTest
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);
    private static readonly Guid Nobody = Guid.Parse("0190a000-0000-7000-8000-00000000dead");

    private StaffingClient accounts = null!;
    private StaffingClient developer = null!;
    private AllocationClient manager = null!;
    private AllocationClient viewer = null!;
    private AllocationClient outsider = null!;
    private Guid company;
    private Guid project;
    private Guid accountsId;
    private Guid developerId;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "CAPA", "Capacity Project", Cancellation);
        accountsId = await Seed.TrackerMemberAsync(company, "M. Accounts", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.AccountManager, accountsId, Cancellation);
        var managerId = await Seed.TrackerMemberAsync(company, "P. Manager", RoleIds.Manager, [project], Cancellation);
        var viewerId = await Seed.TrackerMemberAsync(company, "V. Viewer", RoleIds.Member, [project], Cancellation); // 034: was Viewer. A Member: sees the project, and every staffing operation on it is a Manager's.
        developerId = await Seed.TrackerMemberAsync(company, "D. Developer", Cancellation);
        accounts = Api.Staffing(await IssuedSessionAsync(accountsId, company));
        developer = Api.Staffing(await IssuedSessionAsync(developerId, company));
        manager = Api.Allocations(await IssuedSessionAsync(managerId, company));
        viewer = Api.Allocations(await IssuedSessionAsync(viewerId, company));
        outsider = Api.Allocations(await IssuedSessionAsync(developerId, company));
    }

    [Test]
    public async Task Should_CountApprovedHoursInTheWindowAlone_When_TimeStandsInSeveralStates()
    {
        await Seed.PersonProfileAsync(company, developerId, 40m, Cancellation);
        await Seed.PersonProfileAsync(company, accountsId, 40m, Cancellation);
        await Seed.AllocationAsync(company, project, developerId, 100, Mon, Fri, Cancellation);
        await Seed.AllocationAsync(company, project, accountsId, 100, Mon, Fri, Cancellation);
        var approved = await PeriodAsync(developerId, "APPROVED");
        await HoursAsync(approved, developerId, Mon, 6m);
        await HoursAsync(approved, developerId, Mon.AddDays(1), 2m);
        await HoursAsync(approved, developerId, Fri.AddDays(3), 5m);
        await HoursAsync(await PeriodAsync(accountsId, "SUBMITTED"), accountsId, Mon, 8m);

        var worked = await accounts.PersonAsync(developerId, Mon, Fri, Cancellation);
        var waiting = await accounts.PersonAsync(accountsId, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(worked.ApprovedHours, Is.EqualTo(8.0));
            Assert.That(worked.UtilisationPercent, Is.EqualTo(20));
            Assert.That(waiting.ApprovedHours, Is.EqualTo(0.0));
            Assert.That(waiting.UtilisationPercent, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Should_ListTheOverAllocatedApart_When_TheCompanysCapacityIsRead()
    {
        await Seed.AllocationAsync(company, project, developerId, 100, Mon, Fri, Cancellation);
        var second = await Seed.TrackerProjectAsync(company, "CAPB", "Second Project", Cancellation);
        await Seed.AllocationAsync(company, second, developerId, 1, Mon, Mon, Cancellation);

        var view = await accounts.CapacityAsync(Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.OverAllocated.Select(person => person.Person.Id), Is.EqualTo(new[] { developerId }));
            Assert.That(view.People, Has.Count.EqualTo(4));
            Assert.That(CalendarDay.On(view.From), Is.EqualTo(Mon));
        });
    }

    [Test]
    public async Task Should_AnswerOnesOwnStaffing_When_TheCallerHoldsNoStaffingKey()
    {
        var own = await developer.PersonRawAsync(developerId, Mon, Fri, Cancellation);
        var others = await developer.PersonRawAsync(accountsId, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), own.Content);
            Assert.That(others.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), others.Content);
        });
    }

    [Test]
    public async Task Should_AnswerNotFound_When_NobodyHereHasThatId()
    {
        var response = await accounts.PersonRawAsync(Nobody, Mon, Fri, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [TestCase("/people", "You do not have permission to see this company's skills directory.")]
    [TestCase("/capacity", "You do not have permission to see this company's capacity.")]
    public async Task Should_RefuseTheCompanyRead_When_TheCallerHoldsNoDirectoryKey(string path, string detail)
    {
        var refused = await developer.SendRawAsync(Method.Get, path, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Is.EqualTo(detail));
    }

    [TestCase("/people?from=07-09-2026")]
    [TestCase("/people?skill=java")]
    [TestCase("/capacity?to=soon")]
    [TestCase("/capacity/me?from=2026-09-07")]
    public async Task Should_RefuseTheRequest_When_AParameterCannotBeRead(string path)
    {
        var refused = await accounts.SendRawAsync(Method.Get, path, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
    }

    [Test]
    public async Task Should_RefuseTheWindow_When_OnesOwnCapacityIsAskedBackwards()
    {
        var refused = await developer.MyCapacityRawAsync(Fri, Mon, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Errors?["to"],
            Is.EqualTo(new[] { "The end of the window cannot be before its start." }));
    }

    [Test]
    public async Task Should_SayThereIsNoProfileRatherThanZero_When_OnesOwnHoursWereNeverRecorded()
    {
        var self = await developer.MyCapacityAsync(Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(self.HasProfile, Is.False);
            Assert.That(self.CapacityHours, Is.Null);
            Assert.That(self.AbsenceHours, Is.Null);
        });
    }

    [Test]
    public async Task Should_RemoveTheBar_When_AnAllocationIsDeleted()
    {
        var created = await CreateAsync(50, Mon, Fri);

        var removed = await manager.DeleteRawAsync(project, created.Id, Cancellation);

        var view = await manager.StaffingAsync(project, Mon, Fri, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(view.Allocations, Is.Empty);
            Assert.That(view.People, Is.Empty);
        });
    }

    [Test]
    public async Task Should_ClearTheNote_When_APatchSendsNull()
    {
        var created = await manager.CreateAsync(
            project,
            new AllocationInput(CalendarDay.Of(Fri), "Checkout rework", 50, developerId, CalendarDay.Of(Mon)),
            Cancellation);

        var amended = await manager.PatchAsync(project, created.Id, new CaseBody().With("note", null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Note, Is.EqualTo("Checkout rework"));
            Assert.That(amended.Note, Is.Null);
            Assert.That(amended.Percent, Is.EqualTo(50));
            Assert.That(amended.Person.Id, Is.EqualTo(developerId));
        });
    }

    [TestCase("""{"percent":50,"startsOn":"2026-09-07","endsOn":"2026-09-11"}""", "personId", "Say who is being allocated.")]
    [TestCase(
        """{"personId":"0190a000-0000-7000-8000-00000000dead","percent":50,"startsOn":"2026-09-07","endsOn":"2026-09-11"}""",
        "personId",
        "That account is not a present member of this company.")]
    public async Task Should_RefuseTheAllocation_When_ItNamesNoMember(string body, string field, string message)
    {
        var refused = await manager.SendRawAsync(Method.Post, project, "/allocations", body, Cancellation);

        AssertFieldError(refused, field, message);
    }

    [TestCase(0, "2026-09-07", "2026-09-11", "percent")]
    [TestCase(101, "2026-09-07", "2026-09-11", "percent")]
    [TestCase(50, "2026-09-11", "2026-09-07", "endsOn")]
    public async Task Should_RefuseTheAllocation_When_TheShareOrTheRangeIsWrong(int percent, string from, string to, string field)
    {
        var refused = await manager.SendRawAsync(
            Method.Post,
            project,
            "/allocations",
            $$"""{"personId":"{{developerId:D}}","percent":{{percent}},"startsOn":"{{from}}","endsOn":"{{to}}"}""",
            Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Errors?.Keys, Is.EqualTo(new[] { field }));
    }

    [Test]
    public async Task Should_RefuseThePatch_When_TheShareIsOutsideTheRange()
    {
        var created = await CreateAsync(50, Mon, Fri);

        var refused = await manager.PatchRawAsync(project, created.Id, new CaseBody().With("percent", 101), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Errors?.Keys, Is.EqualTo(new[] { "percent" }));
    }

    [TestCase("""[80]""")]
    [TestCase("""{"percent":"most"}""")]
    public async Task Should_RefuseThePatch_When_TheBodyIsNotAnAllocation(string body)
    {
        var created = await CreateAsync(50, Mon, Fri);

        var refused = await manager.SendRawAsync(Method.Patch, project, $"/allocations/{created.Id:D}", body, Cancellation);

        AssertFieldError(refused, "body", "The request body could not be read as an allocation.");
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheAllocationIsUnknown()
    {
        var patched = await manager.PatchRawAsync(project, Nobody, new CaseBody().With("percent", 10), Cancellation);
        var removed = await manager.DeleteRawAsync(project, Nobody, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(patched.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), patched.Content);
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), removed.Content);
        });
    }

    [TestCase("GET", "/staffing", null, "You do not have permission to see this project's staffing.")]
    [TestCase("POST", "/allocations", "{}", "You do not have permission to allocate people to this project.")]
    [TestCase(
        "PATCH",
        "/allocations/0190a000-0000-7000-8000-00000000dead",
        "{}",
        "You do not have permission to change this project's allocations.")]
    [TestCase(
        "DELETE",
        "/allocations/0190a000-0000-7000-8000-00000000dead",
        null,
        "You do not have permission to change this project's allocations.")]
    public async Task Should_RefuseTheProjectOperation_When_TheCallerSeesTheProjectWithoutTheKey(
        string method, string path, string? body, string detail)
    {
        var refused = await viewer.SendRawAsync(Enum.Parse<Method>(method, true), project, path, body, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Is.EqualTo(detail));
    }

    [TestCase("GET", "/staffing", null)]
    [TestCase("POST", "/allocations", "{}")]
    [TestCase("PATCH", "/allocations/0190a000-0000-7000-8000-00000000dead", "{}")]
    [TestCase("DELETE", "/allocations/0190a000-0000-7000-8000-00000000dead", null)]
    public async Task Should_AnswerNotFound_When_TheCallerCannotSeeTheProject(string method, string path, string? body)
    {
        var response = await outsider.SendRawAsync(Enum.Parse<Method>(method, true), project, path, body, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    private Task<Allocation> CreateAsync(int percent, DateOnly from, DateOnly to) =>
        manager.CreateAsync(
            project, new AllocationInput(CalendarDay.Of(to), null, percent, developerId, CalendarDay.Of(from)), Cancellation);

    private Task<Guid> PeriodAsync(Guid personId, string state) =>
        Seed.TimesheetPeriodAsync(
            company, new BillingPeriodRow(personId, new(2026, 9, 1), new(2026, 9, 15), state), Cancellation);

    private Task HoursAsync(Guid periodId, Guid personId, DateOnly spentOn, decimal hours) =>
        Seed.NonIssueEntryAsync(company, new BillingEntryRow(periodId, personId, spentOn, hours), "MEETING", Cancellation);

    private static void AssertFieldError(RestResponse response, string field, string message)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var errors = ApiClient.Deserialize<Problem>(response).Errors;
        Assert.That(errors?.Keys, Is.EqualTo(new[] { field }), response.Content);
        Assert.That(errors![field], Is.EqualTo(new[] { message }));
    }
}
