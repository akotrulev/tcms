using Tcms.Http.Contract;

namespace Tcms.Assist.UnitTests;

/// <summary>What the gateway sends: its secret, and a run's report.</summary>
[TestFixture]
public sealed class GatewayInputTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef";

    [TestCase("Bearer " + Secret, true)]
    [TestCase("bearer " + Secret, true)]
    [TestCase("Bearer " + Secret + "x", false)]
    [TestCase("Bearer 0123456789abcdef0123456789abcde", false)]
    [TestCase("Basic " + Secret, false)]
    [TestCase(Secret, false)]
    [TestCase("", false)]
    public void Should_OpenOnlyToTheSecretAsABearer(string header, bool open)
    {
        Assert.That(GatewaySecretGate.Matches(header, Secret), Is.EqualTo(open));
    }

    [TestCase(null)]
    [TestCase("")]
    public void Should_OpenToNobody_When_NoSecretIsConfigured(string? secret)
    {
        Assert.That(GatewaySecretGate.Matches("Bearer ", secret), Is.False);
    }

    [TestCase("DONE", AiJobResultOutcome.DONE)]
    [TestCase("FAILED", AiJobResultOutcome.FAILED)]
    [TestCase("RETRY", AiJobResultOutcome.RETRY)]
    [TestCase("KEY_REFUSED", AiJobResultOutcome.KEY_REFUSED)]
    public void Should_ReadTheOutcome_When_TheReportIsValid(string outcome, AiJobResultOutcome expected)
    {
        var (report, _) = AiRunReport.Validate(new AiJobResultBody(outcome, null, null, "claude-sonnet-5-5", 0, 0));

        Assert.That(report?.Outcome, Is.EqualTo(expected));
    }

    [TestCase("done", null, null, "m", 1L, 1L, "outcome")]
    [TestCase("DONE", null, null, " ", 1L, 1L, "model")]
    [TestCase("DONE", null, null, "m", -1L, 1L, "inputTokens")]
    [TestCase("DONE", null, null, "m", 1L, null, "outputTokens")]
    public void Should_NameTheWrongField(
        string outcome, string? code, string? summary, string model, long? input, long? output, string field)
    {
        var (_, errors) = AiRunReport.Validate(new AiJobResultBody(outcome, code, summary, model, input, output));

        Assert.That(errors.Keys, Is.EqualTo(new[] { field }));
    }

    [TestCase(100, 2000, 0)]
    [TestCase(101, 2001, 2)]
    public void Should_BoundTheCodeAndTheSummary(int code, int summary, int refused)
    {
        var (_, errors) = AiRunReport.Validate(
            new AiJobResultBody("FAILED", new string('c', code), new string('s', summary), "m", 1, 1));

        Assert.That(errors, Has.Count.EqualTo(refused));
    }

    [TestCase(null, null, 0, 50)]
    [TestCase(-1, 0, 0, 50)]
    [TestCase(2, 500, 2, 200)]
    [TestCase(1, 25, 1, 25)]
    public void Should_ClampThePage(int? page, int? size, int number, int length)
    {
        Assert.That(AiJobReader.PageOf(page, size), Is.EqualTo((number, length)));
    }

    [Test]
    public void Should_StartAfterTheCompanyLastServed()
    {
        var rotation = new ClaimRotation();
        Guid[] companies = [AiJobBuilder.Id(1), AiJobBuilder.Id(2), AiJobBuilder.Id(3)];

        var first = rotation.Order(companies);
        rotation.Served(companies[1]);
        var next = rotation.Order(companies);
        rotation.Served(AiJobBuilder.Id(9));

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(companies));
            Assert.That(next, Is.EqualTo(new[] { companies[2], companies[0], companies[1] }));
            Assert.That(rotation.Order(companies), Is.EqualTo(companies), "a company that is gone starts at the first");
        });
    }

    [Test]
    public void Should_NameTheProjectAndTheOneTool_When_ACheckIsClaimed()
    {
        var kind = new AgentCheckJobKind();

        var instructions = kind.Instructions(new AiJobSubject(AiJobBuilder.Id(3), "Alpha Payments", default));

        Assert.Multiple(() =>
        {
            Assert.That(instructions, Does.Contain("Alpha Payments"));
            Assert.That(kind.Tools, Is.EqualTo(new[] { "tcms_whoami" }));
        });
    }
}
