using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// The operations no ported Java class drives: profiles, the skill vocabulary and the absences' list and delete, from the Java
/// <c>ProfileService</c> (plan 032 B4).
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class ProfileAndAbsenceTests : BothBackendsTest
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);
    private static readonly Guid Nobody = Guid.Parse("0190a000-0000-7000-8000-00000000dead");

    private StaffingClient manager = null!;
    private StaffingClient developer = null!;
    private Guid managerId;
    private Guid developerId;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        managerId = await Seed.TrackerMemberAsync(company, "M. Manager", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.AccountManager, managerId, Cancellation);
        developerId = await Seed.TrackerMemberAsync(company, "D. Developer", Cancellation);
        manager = Api.Staffing(await IssuedSessionAsync(managerId, company));
        developer = Api.Staffing(await IssuedSessionAsync(developerId, company));
    }

    [Test]
    public async Task Should_StoreTheProfileAndDeriveTheYears_When_AFirstOneIsPut()
    {
        var since = DateOnly.FromDateTime(TargetNow.UtcDateTime).AddYears(-6).AddDays(-2);

        var response = await PutProfileAsync(
            developerId,
            $$"""{"weeklyHours":37.5,"jobTitle":"Engineer","location":"Sofia","experienceSince":"{{CalendarDay.Iso(since)}}"}""");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var stored = ApiClient.Deserialize<PersonProfile>(response);
        Assert.Multiple(() =>
        {
            Assert.That(stored.PersonId, Is.EqualTo(developerId));
            Assert.That(stored.WeeklyHours, Is.EqualTo(37.5));
            Assert.That(stored.JobTitle, Is.EqualTo("Engineer"));
            Assert.That(stored.Location, Is.EqualTo("Sofia"));
            Assert.That(stored.ExperienceYears, Is.EqualTo(6));
        });
    }

    [Test]
    public async Task Should_ReplaceEveryField_When_AProfileIsPutAgain()
    {
        await PutProfileAsync(developerId, """{"weeklyHours":40,"jobTitle":"Engineer","location":"Sofia"}""");

        await PutProfileAsync(developerId, """{"weeklyHours":20}""");

        var person = await manager.PersonAsync(developerId, Mon, Fri, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(person.CapacityHours, Is.EqualTo(20.0));
            Assert.That(person.Profile?.JobTitle, Is.Null);
            Assert.That(person.Profile?.ExperienceYears, Is.Null);
        });
    }

    [Test]
    public async Task Should_StoreZeroHours_When_AFirstProfileContractsNone()
    {
        var response = await PutProfileAsync(developerId, """{"weeklyHours":0}""");

        var person = await manager.PersonAsync(developerId, Mon, Fri, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<PersonProfile>(response).WeeklyHours, Is.Zero, response.Content);
            Assert.That(person.CapacityHours, Is.Zero);
        });
    }

    [TestCase("""{"weeklyHours":-1}""", "Contracted hours run from 0 to 80 a week.")]
    [TestCase("""{"weeklyHours":80.5}""", "Contracted hours run from 0 to 80 a week.")]
    [TestCase(
        "{}",
        "Say how many hours a week this person is contracted for. It is the only input to their capacity, and a profile without "
        + "it would show em dashes on every screen that has one.")]
    public async Task Should_RefuseTheHours_When_TheyAreAbsentOrOutsideTheRange(string body, string message)
    {
        var refused = await PutProfileAsync(developerId, body);

        AssertFieldError(refused, "weeklyHours", message);
    }

    [Test]
    public async Task Should_RefuseTheProfile_When_TheCallerHoldsNoProfileKey()
    {
        var refused = await developer.SendRawAsync(
            Method.Put, $"/people/{developerId:D}/profile", """{"weeklyHours":40}""", Cancellation);

        AssertForbidden(refused, "You do not have permission to maintain staffing profiles.");
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheProfileIsForNobodyHere()
    {
        var response = await PutProfileAsync(Nobody, """{"weeklyHours":40}""");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_ListTheVocabularyByName_When_SkillsWereAddedOutOfOrder()
    {
        await manager.CreateSkillAsync(new SkillInput("zig"), Cancellation);
        await manager.CreateSkillAsync(new SkillInput("  Ada  "), Cancellation);

        var response = await manager.SendRawAsync(Method.Get, "/skills", null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            ApiClient.Deserialize<List<Skill>>(response).Select(skill => skill.Name), Is.EqualTo(new[] { "Ada", "zig" }));
    }

    [TestCase("\"   \"")]
    [TestCase("\"123456789012345678901234567890123456789012345678901234567890123456789012345678901\"")]
    [TestCase("null")]
    public async Task Should_RefuseTheName_When_ItIsBlankAbsentOrTooLong(string name)
    {
        var refused = await manager.SendRawAsync(Method.Post, "/skills", $$"""{"name":{{name}}}""", Cancellation);

        AssertFieldError(refused, "name", "A skill needs a name of at most 80 characters.");
    }

    [Test]
    public async Task Should_RefuseTheVocabulary_When_TheCallerHoldsNoDirectoryKey()
    {
        var refused = await developer.SendRawAsync(Method.Get, "/skills", null, Cancellation);

        AssertForbidden(refused, "You do not have permission to see this company's skills.");
    }

    [Test]
    public async Task Should_RefuseANewSkill_When_TheCallerHoldsNoProfileKey()
    {
        var refused = await developer.CreateSkillRawAsync(new SkillInput("Rust"), Cancellation);

        AssertForbidden(refused, "You do not have permission to add to this company's skill vocabulary.");
    }

    [Test]
    public async Task Should_TakeOffWhatTheSetDoesNotName_When_SkillsArePutAgain()
    {
        var ada = await manager.CreateSkillAsync(new SkillInput("Ada"), Cancellation);
        var zig = await manager.CreateSkillAsync(new SkillInput("Zig"), Cancellation);
        await manager.PutSkillsAsync(developerId, new PersonSkillsInput([ada.Id, zig.Id]), Cancellation);

        var held = await manager.PutSkillsAsync(developerId, new PersonSkillsInput([zig.Id, zig.Id]), Cancellation);

        var person = await manager.PersonAsync(developerId, Mon, Fri, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(held.Select(skill => skill.Name), Is.EqualTo(new[] { "Zig" }));
            Assert.That(person.Skills.Select(skill => skill.Name), Is.EqualTo(new[] { "Zig" }));
        });
    }

    [TestCase(
        "{}",
        "Send the whole set. An absent list is not an empty one — this operation replaces what is there, so the two would mean "
        + "different things.")]
    [TestCase(
        """{"skillIds":["0190a000-0000-7000-8000-00000000dead"]}""",
        "One of those skills is not in this company's vocabulary. Add it first — a skill is a word a client chose, so nothing "
        + "here invents one.")]
    public async Task Should_RefuseTheSet_When_ItIsAbsentOrNamesAnUnknownSkill(string body, string message)
    {
        var refused = await manager.SendRawAsync(Method.Put, $"/people/{developerId:D}/skills", body, Cancellation);

        AssertFieldError(refused, "skillIds", message);
    }

    [Test]
    public async Task Should_RefuseTheSet_When_TheCallerHoldsNoProfileKey()
    {
        var refused = await developer.PutSkillsRawAsync(developerId, new PersonSkillsInput([]), Cancellation);

        AssertForbidden(refused, "You do not have permission to maintain people's skills.");
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheSetIsForNobodyHere()
    {
        var response = await manager.PutSkillsRawAsync(Nobody, new PersonSkillsInput([]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_ListTheAbsencesTouchingTheWindowEarliestFirst_When_APersonReadsTheirOwn()
    {
        await RecordAsync(Fri, Fri, AbsenceKind.SICK);
        await RecordAsync(Mon.AddDays(-3), Mon, AbsenceKind.LEAVE);
        await RecordAsync(Fri.AddDays(30), Fri.AddDays(31), AbsenceKind.OTHER);

        var response = await ListAsync(developer, developerId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            ApiClient.Deserialize<List<Absence>>(response)
                .Select(absence => (absence.Kind, CalendarDay.On(absence.StartsOn), absence.DayFraction)),
            Is.EqualTo(new[] { (AbsenceKind.LEAVE, Mon.AddDays(-3), 1.0), (AbsenceKind.SICK, Fri, 1.0) }));
    }

    [Test]
    public async Task Should_ListAnothersAbsences_When_TheCallerHoldsTheDirectoryKey()
    {
        await RecordAsync(Mon, Mon, AbsenceKind.LEAVE);

        var response = await ListAsync(manager, developerId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(ApiClient.Deserialize<List<Absence>>(response), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Should_RefuseAnothersAbsences_When_TheCallerHoldsNoDirectoryKey()
    {
        var refused = await ListAsync(developer, managerId);

        AssertForbidden(refused, "You do not have permission to read somebody else's absences.");
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheAbsencesAreNobodysHere()
    {
        var listed = await ListAsync(manager, Nobody);
        var recorded = await manager.CreateAbsenceRawAsync(
            Nobody, new AbsenceInput(null, CalendarDay.Of(Mon), AbsenceKind.LEAVE, null, CalendarDay.Of(Mon)), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), listed.Content);
            Assert.That(recorded.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), recorded.Content);
        });
    }

    [TestCase("""{"startsOn":"2026-09-07","kind":"LEAVE"}""", "startsOn", "An absence needs a first and a last day.")]
    [TestCase(
        """{"startsOn":"2026-09-07","endsOn":"2026-09-06","kind":"LEAVE"}""", "endsOn", "The last day cannot be before the first.")]
    [TestCase("""{"startsOn":"2026-09-07","endsOn":"2026-09-07"}""", "kind", "Say what kind of absence this is.")]
    [TestCase(
        """{"startsOn":"2026-09-07","endsOn":"2026-09-07","kind":"LEAVE","dayFraction":0.1}""",
        "dayFraction",
        "A day's absence runs from a quarter of it to all of it. Leave it out for a whole day.")]
    public async Task Should_RefuseTheAbsence_When_AFieldIsWrong(string body, string field, string message)
    {
        var refused = await developer.SendRawAsync(Method.Post, $"/people/{developerId:D}/absences", body, Cancellation);

        AssertFieldError(refused, field, message);
    }

    [Test]
    public async Task Should_RefuseTheBody_When_TheKindIsNotOneTheContractLists()
    {
        var refused = await developer.SendRawAsync(
            Method.Post,
            $"/people/{developerId:D}/absences",
            """{"startsOn":"2026-09-07","endsOn":"2026-09-07","kind":"SABBATICAL"}""",
            Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
    }

    [Test]
    public async Task Should_GiveTheHoursBack_When_APersonRemovesTheirOwnAbsence()
    {
        await PutProfileAsync(developerId, """{"weeklyHours":40}""");
        var absence = await RecordAsync(Mon, Mon, AbsenceKind.LEAVE);

        var removed = await DeleteAsync(developer, developerId, absence.Id);

        var self = await developer.MyCapacityAsync(Mon, Fri, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(self.CapacityHours, Is.EqualTo(40.0));
        });
    }

    [Test]
    public async Task Should_RemoveAnothersAbsence_When_TheCallerHoldsTheAbsenceKey()
    {
        var absence = await RecordAsync(Mon, Mon, AbsenceKind.LEAVE);

        var removed = await DeleteAsync(manager, developerId, absence.Id);

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
    }

    [Test]
    public async Task Should_RefuseTheRemoval_When_TheAbsenceIsSomebodyElses()
    {
        var refused = await DeleteAsync(developer, managerId, Nobody);

        AssertForbidden(refused, "You do not have permission to remove somebody else's absence.");
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheAbsenceIsNotThatPersons()
    {
        var absence = await RecordAsync(Mon, Mon, AbsenceKind.LEAVE);

        var removed = await DeleteAsync(manager, managerId, absence.Id);

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), removed.Content);
    }

    private Task<RestResponse> PutProfileAsync(Guid userId, string body) =>
        manager.SendRawAsync(Method.Put, $"/people/{userId:D}/profile", body, Cancellation);

    private Task<Absence> RecordAsync(DateOnly from, DateOnly to, AbsenceKind kind) =>
        developer.CreateAbsenceAsync(
            developerId, new AbsenceInput(null, CalendarDay.Of(to), kind, null, CalendarDay.Of(from)), Cancellation);

    private Task<RestResponse> ListAsync(StaffingClient client, Guid userId) =>
        client.SendRawAsync(
            Method.Get,
            $"/people/{userId:D}/absences?from={CalendarDay.Iso(Mon)}&to={CalendarDay.Iso(Fri)}",
            null,
            Cancellation);

    private Task<RestResponse> DeleteAsync(StaffingClient client, Guid userId, Guid absenceId) =>
        client.SendRawAsync(Method.Delete, $"/people/{userId:D}/absences/{absenceId:D}", null, Cancellation);

    private static void AssertFieldError(RestResponse response, string field, string message)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var errors = ApiClient.Deserialize<Problem>(response).Errors;
        Assert.That(errors?.Keys, Is.EqualTo(new[] { field }), response.Content);
        Assert.That(errors![field], Is.EqualTo(new[] { message }));
    }

    private static void AssertForbidden(RestResponse response, string detail)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Is.EqualTo(detail));
    }
}
