using Tcms.Execution.Schedules;
using Tcms.Execution.UnitTests.Runs;

namespace Tcms.Execution.UnitTests.Schedules;

[TestFixture]
public sealed class RunScheduleEditTests
{
    private static readonly RunScheduleScopeBody SmokeTag = new(null, null, null, ["smoke"]);

    private static readonly RunScheduleBody Good =
        new("  Nightly  ", " 0 0 7 * * MON-FRI ", " Europe/Sofia ", SmokeTag, null, null, null);

    [Test]
    public void Should_TrimAndEnable_When_TheBodyIsWhole()
    {
        var edit = ValidOf(Good);

        Assert.That(
            edit,
            Is.EqualTo(new RunScheduleEdit(
                "Nightly",
                "0 0 7 * * MON-FRI",
                "Europe/Sofia",
                """{"caseIds":[],"suiteIds":[],"tags":["smoke"]}""",
                null,
                null,
                true)));
    }

    [Test]
    public void Should_Disable_When_TheBodySaysSo() => Assert.That(ValidOf(Good with { Enabled = false }).Enabled, Is.False);

    [Test]
    public void Should_StoreEveryArmOnce_When_TheScopeRepeatsItself()
    {
        var id = TestIds.Of(1);
        var body = Good with
        {
            Scope = new RunScheduleScopeBody(TestIds.Of(2), [id, null, id], [id], [" smoke ", "smoke", "  "]),
            ConfigurationId = TestIds.Of(3),
            AssigneeId = TestIds.Of(4),
        };

        var edit = ValidOf(body, assigneeExists: true, configurationOk: true);

        Assert.Multiple(() =>
        {
            Assert.That(
                edit.ScopeRequest,
                Is.EqualTo($$"""{"planId":"{{TestIds.Of(2)}}","caseIds":["{{id}}"],"suiteIds":["{{id}}"],"tags":["smoke"]}"""));
            Assert.That(edit.ConfigurationId, Is.EqualTo(TestIds.Of(3)));
            Assert.That(edit.AssigneeId, Is.EqualTo(TestIds.Of(4)));
        });
    }

    [Test]
    public void Should_CollectEveryFaultInFieldOrder_When_TheBodyIsEmpty()
    {
        var errors = ErrorsOf(new RunScheduleBody(" ", null, null, null, TestIds.Of(1), TestIds.Of(2), null));

        Assert.That(
            errors.Keys, Is.EqualTo(new[] { "name", "cronExpression", "zoneId", "scope", "assigneeId", "configurationId" }));
        Assert.Multiple(() =>
        {
            Assert.That(errors["name"], Is.EqualTo(new[] { "Enter a name for this schedule." }));
            Assert.That(
                errors["cronExpression"],
                Is.EqualTo(new[] { "Enter a schedule, for example \"0 0 7 * * MON-FRI\" — every weekday at 07:00." }));
            Assert.That(
                errors["zoneId"],
                Is.EqualTo(new[] { "Choose a time zone. \"Every weekday at 07:00\" is not a time without one." }));
            Assert.That(errors["assigneeId"], Is.EqualTo(new[] { "That person is not a member of this company." }));
            Assert.That(errors["configurationId"], Is.EqualTo(new[] { "That configuration is not in this project." }));
        });
    }

    [Test]
    public void Should_RefuseTheName_When_ItIsOverTheCap() =>
        Assert.That(
            ErrorsOf(Good with { Name = new string('N', 201) })["name"],
            Is.EqualTo(new[] { "Keep the name under 200 characters." }));

    [Test]
    public void Should_RefuseTheExpression_When_ItIsOverTheCap() =>
        Assert.That(
            ErrorsOf(Good with { CronExpression = new string('1', 101) })["cronExpression"],
            Is.EqualTo(new[] { "Keep the expression under 100 characters." }));

    [Test]
    public void Should_SayWhatSixFieldsAre_When_TheExpressionCannotBeRead() =>
        Assert.That(
            ErrorsOf(Good with { CronExpression = "nonsense" })["cronExpression"][0],
            Does.StartWith("That is not a schedule this server can read. It takes six fields"));

    [Test]
    public void Should_AskForAnIanaId_When_TheZoneIsUnknown() =>
        Assert.That(
            ErrorsOf(Good with { ZoneId = "Nowhere/AtAll" })["zoneId"],
            Is.EqualTo(new[] { "That is not a time zone this server knows — use an IANA id such as \"Europe/Sofia\"." }));

    [Test]
    public void Should_RefuseTheScopeOnce_When_TwoTagsAreTooLong()
    {
        var body = Good with { Scope = new RunScheduleScopeBody(null, null, null, [new string('a', 61), new string('b', 61)]) };

        Assert.That(ErrorsOf(body)["scope"], Is.EqualTo(new[] { "Keep each tag under 60 characters." }));
    }

    private static RunScheduleEdit ValidOf(
        RunScheduleBody body, bool assigneeExists = false, bool configurationOk = false) =>
        ((RunScheduleEdit.Outcome.Valid)RunScheduleEdit.Validate(body, assigneeExists, configurationOk)).Edit;

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(RunScheduleBody body) =>
        ((RunScheduleEdit.Outcome.Invalid)RunScheduleEdit.Validate(body, assigneeExists: false, configurationOk: false)).Errors;
}
