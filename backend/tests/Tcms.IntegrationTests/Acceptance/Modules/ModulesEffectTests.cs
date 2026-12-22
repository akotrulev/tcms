using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>AC9, AC11, AC13, AC16 and AC17: what a switch changes elsewhere, what it leaves alone, and when it applies.</summary>
[TestFixture]
public sealed class ModulesEffectTests : ModulesTest
{
    private static readonly DateOnly From = new(2026, 8, 3);
    private static readonly DateOnly To = new(2026, 8, 16);

    [Test]
    [Category("AC9")]
    [Category("TP-020")]
    public async Task Should_ServeNoClientAndRefuseOneOnCreate_When_ClientsIsOff()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var records = await Seeder.RecordsAsync(company, admin, Cancellation);
        var session = await Seeder.SessionAsync(admin, company);
        var projects = Api.Projects(session);
        await Modules(session).SetAsync(ModulesExpected.Switches(time: true, staffing: true, clients: false, billing: false), Cancellation);

        var read = await projects.GetAsync(records.ProjectId, Cancellation);
        var listed = await projects.ListAsync(Cancellation);
        var refused = await projects.CreateRawAsync(
            new ProjectInput(records.ClientId, null, null, null, "KITB", "Kite B"), Cancellation);
        var created = await projects.CreateAsync(
            new ProjectInput(null, null, null, null, "KITA", "Kite A"), HttpStatusCode.Created, Cancellation);
        var after = await projects.ListAsync(Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        var problem = ApiClient.Deserialize<Problem>(refused);
        Assert.Multiple(() =>
        {
            Assert.That(read.Client, Is.Null, "one project");
            Assert.That(listed.Select(project => project.Client), Is.All.Null, "the list");
            Assert.That(problem.Type, Is.EqualTo(ModulesExpected.Type));
            Assert.That(problem.Detail, Is.EqualTo(ModulesExpected.Clients));
            Assert.That(created.Client, Is.Null, "created without a client");
            Assert.That(after.Select(project => project.Key), Is.EquivalentTo(new[] { "MOD", "KITA" }), "no project KITB");
        });
    }

    [Test]
    [Category("AC11")]
    [Category("TP-021")]
    public async Task Should_ServeNoApprovedHoursOrUtilisation_When_TimeIsOffAndStaffingOn()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var records = await Seeder.RecordsAsync(company, admin, Cancellation);
        var session = await Seeder.SessionAsync(admin, company);
        var staffing = Api.Staffing(session);
        var before = await staffing.PersonAsync(records.PersonId, From, To, Cancellation);
        Assert.That(before.ApprovedHours, Is.EqualTo(8), "the arranged approved hours are served while Time is on");

        await Modules(session).SetAsync(ModulesExpected.Switches(time: false, staffing: true, clients: true, billing: false), Cancellation);

        var people = await staffing.PeopleAsync(From, To, [], null, Cancellation);
        var person = await staffing.PersonAsync(records.PersonId, From, To, Cancellation);
        var capacity = await staffing.CapacityAsync(From, To, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(people.Select(row => row.Person.Id), Does.Contain(records.PersonId), "people");
            Assert.That(people.Select(row => row.ApprovedHours), Is.All.Null, "people approvedHours");
            Assert.That(people.Select(row => row.UtilisationPercent), Is.All.Null, "people utilisationPercent");
            Assert.That(person.ApprovedHours, Is.Null, "person approvedHours");
            Assert.That(person.UtilisationPercent, Is.Null, "person utilisationPercent");
            Assert.That(person.AllocatedPercent, Is.EqualTo(50), "the allocation stays");
            Assert.That(capacity.People.Select(row => row.Person.Id), Does.Contain(records.PersonId), "capacity");
            Assert.That(capacity.People.Select(row => row.ApprovedHours), Is.All.Null, "capacity approvedHours");
            Assert.That(capacity.People.Select(row => row.UtilisationPercent), Is.All.Null, "capacity utilisationPercent");
        });
    }

    [Test]
    [Category("AC13")]
    [Category("TP-022")]
    public async Task Should_HaveEverythingAsItWas_When_TheModulesAreSwitchedOffAndOnAgain()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var records = await Seeder.RecordsAsync(company, admin, Cancellation);
        var session = await Seeder.SessionAsync(admin, company);
        var projects = Api.Projects(session);
        var settingsSaved = await projects.SaveSettingsRawAsync(records.ProjectId, TrackTimeBodies.Full(trackTime: false), Cancellation);
        Assert.That(settingsSaved.StatusCode, Is.EqualTo(HttpStatusCode.OK), settingsSaved.Content);
        var before = await Snapshot.TakeAsync(company, Cancellation, "audit_event");

        await Modules(session).SetAsync(ModulesExpected.AllOff, Cancellation);
        var whileOff = await Api.Me(session).PermissionsAsync(null, HttpStatusCode.OK, Cancellation);
        await Modules(session).SetAsync(ModulesExpected.AllOn, Cancellation);

        var after = await Snapshot.TakeAsync(company, Cancellation, "audit_event");
        var settings = await projects.SettingsAsync(records.ProjectId, Cancellation);
        var project = await projects.GetAsync(records.ProjectId, Cancellation);
        var client = await Api.Crm(session).GetAsync(records.ClientId, Cancellation);
        var invoices = await Api.Billing(session).InvoicesAsync(null, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(whileOff.Modules, Is.EqualTo(ModulesExpected.AllOff), "they were off in between");
            Assert.That(after, Is.EqualTo(before), "every record of the company");
            Assert.That(settings.TrackTime, Is.False, "Track time");
            Assert.That(project.Client?.Name, Is.EqualTo("Harbor Co"), "the project's client");
            Assert.That(client.Contacts.Select(contact => contact.Name), Is.EqualTo(new[] { "Mia Chen" }), "contacts");
            Assert.That(invoices.Select(invoice => invoice.Id), Is.EqualTo(new[] { records.InvoiceId }), "the draft invoice");
        });
    }

    [Test]
    [Category("AC16")]
    [Category("TP-023")]
    public async Task Should_LeaveTheOtherCompanyAlone_When_OneCompanySwitchesItsModulesOff()
    {
        var company = await Seed.NamedCompanyAsync("Northwind Retail", Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var session = await Seeder.SessionAsync(admin, company);
        var other = await Seed.NamedCompanyAsync("Vertex Health", Cancellation);
        var otherAdmin = await Seeder.AdminAsync(other, Cancellation);
        var otherRecords = await Seeder.RecordsAsync(other, otherAdmin, Cancellation);
        var otherSession = await Seeder.SessionAsync(otherAdmin, other);

        await Modules(session).SetAsync(ModulesExpected.AllOff, Cancellation);

        var own = await Api.Me(session).PermissionsAsync(null, HttpStatusCode.OK, Cancellation);
        var theirs = await Api.Me(otherSession).PermissionsAsync(null, HttpStatusCode.OK, Cancellation);
        var people = await Api.Staffing(otherSession).PeopleAsync(From, To, [], null, Cancellation);
        var clients = await Api.Crm(otherSession).ListAsync(Cancellation);
        var changes = await Stored.ModuleChangesAsync(other, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(own.Modules, Is.EqualTo(ModulesExpected.AllOff), "the company that switched");
            Assert.That(theirs.Modules, Is.EqualTo(ModulesExpected.AllOn), "the other company");
            Assert.That(people.Select(row => row.Person.Id), Does.Contain(otherRecords.PersonId));
            Assert.That(clients.Select(client => client.Id), Is.EqualTo(new[] { otherRecords.ClientId }));
            Assert.That(changes, Is.Zero, "no event in the other company");
        });
    }

    [Test]
    [Category("AC17")]
    [Category("TP-024")]
    public async Task Should_ApplyToAnotherMembersNextRequest_When_TheSessionWasOpenedBefore()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var project = await Seed.ProjectAsync(company, "MOD", Cancellation);
        var member = await Seeder.MemberAsync(company, project, RoleIds.Member, Cancellation);
        var memberSession = await Seeder.SessionAsync(member, company);
        var timesheets = Api.Timesheets(memberSession);
        await timesheets.ListAsync(null, Cancellation);
        var wanted = ModulesExpected.Switches(time: false, staffing: true, clients: true, billing: false);

        await Modules(await Seeder.SessionAsync(admin, company)).SetAsync(wanted, Cancellation);

        var companyWide = await Api.Me(memberSession).PermissionsAsync(null, HttpStatusCode.OK, Cancellation);
        var onProject = await Api.Me(memberSession).PermissionsAsync(project, HttpStatusCode.OK, Cancellation);
        var refused = await timesheets.ListRawAsync(null, Cancellation);
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        var problem = ApiClient.Deserialize<Problem>(refused);
        Assert.Multiple(() =>
        {
            Assert.That(companyWide.Modules, Is.EqualTo(wanted), "without projectId");
            Assert.That(onProject.Modules, Is.EqualTo(wanted), "with projectId");
            Assert.That(problem.Type, Is.EqualTo(ModulesExpected.Type));
            Assert.That(problem.Detail, Is.EqualTo(ModulesExpected.Time));
        });
    }
}
