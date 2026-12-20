namespace Tcms.Reporting.UnitTests;

/// <summary>What a report's parameter object is read as, and the sentence each bad one is refused with.</summary>
[TestFixture]
public sealed class ReportParametersTests
{
    private const string Id = "00000000-0000-7000-8000-000000000001";

    [TestCase("")]
    [TestCase("  ")]
    [TestCase("{}")]
    public void Should_HoldNothing_When_TheTextIsBlankOrEmpty(string json) =>
        Assert.That(ReportParameters.Parse(json).Entries(), Is.Empty);

    [TestCase("[]", "ARRAY")]
    [TestCase("\"run\"", "STRING")]
    [TestCase("7", "NUMBER")]
    [TestCase("true", "BOOLEAN")]
    [TestCase("null", "NULL")]
    public void Should_Refuse_When_TheTextIsNotAnObject(string json, string type) =>
        Assert.That(
            () => ReportParameters.Parse(json),
            Throws.ArgumentException.With.Message.EqualTo($"Report parameters must be a JSON object, not {type}"));

    [Test]
    public void Should_Refuse_When_TheTextIsNotJson() =>
        Assert.That(
            () => ReportParameters.Parse("{"),
            Throws.ArgumentException.With.Message.EqualTo("Report parameters are not valid JSON"));

    [Test]
    public void Should_ListEveryParameterAsSent_When_Asked()
    {
        var entries = ReportParameters.Parse("""{"z":"é","n":1.5,"o":{ "a": [1, "b"] },"x":null,"z":"last"}""").Entries();

        Assert.That(entries, Is.EqualTo(new ReportModel.Entry[]
        {
            new("z", "last"), new("n", "1.5"), new("o", """{"a":[1,"b"]}"""), new("x", "null"),
        }));
    }

    [Test]
    public void Should_WriteTheOverrideOverTheBaseKeyByKey_When_Merged()
    {
        var merged = ReportParameters.Merge("""{"a":1,"b":{"c":1,"d":2}}""", """{"b":{"c":3},"e":"é"}""");

        Assert.That(merged, Is.EqualTo("""{"a":1,"b":{"c":3},"e":"é"}"""));
    }

    [Test]
    public void Should_KeepTheBase_When_TheOverrideIsBlank() =>
        Assert.That(ReportParameters.Merge("""{"a":1}""", ""), Is.EqualTo("""{"a":1}"""));

    [Test]
    public void Should_ReadTheId_When_ARequiredIdIsGiven() =>
        Assert.That(ReportParameters.Parse($$"""{"runId":"{{Id}}"}""").RequireUuid("runId"), Is.EqualTo(Guid.Parse(Id)));

    [TestCase("{}", "This report needs a 'runId' parameter")]
    [TestCase("""{"runId":null}""", "This report needs a 'runId' parameter")]
    [TestCase("""{"runId":5}""", "This report needs a 'runId' parameter")]
    [TestCase("""{"runId":"TR-1"}""", "'runId' is not a valid id")]
    public void Should_Refuse_When_ARequiredIdIsNotThereInAUsableForm(string json, string sentence) =>
        Assert.That(
            () => ReportParameters.Parse(json).RequireUuid("runId"),
            Throws.ArgumentException.With.Message.EqualTo(sentence));

    [TestCase("{}")]
    [TestCase("""{"policy":null}""")]
    [TestCase("""{"policy":3}""")]
    [TestCase("""{"policy":" "}""")]
    public void Should_ReadNoText_When_TheParameterIsAbsentOrNotText(string json) =>
        Assert.That(ReportParameters.Parse(json).OptionalText("policy"), Is.Null);

    [TestCase("{}")]
    [TestCase("""{"sources":null}""")]
    [TestCase("""{"sources":[]}""")]
    [TestCase("""{"sources":""}""")]
    [TestCase("""{"sources":[null," "]}""")]
    public void Should_NotNarrow_When_AListIsAbsentOrEmpty(string json) =>
        Assert.That(ReportParameters.Parse(json).TextList("sources"), Is.Empty);

    [TestCase("""{"sources":" MANUAL "}""")]
    [TestCase("""{"sources":[" MANUAL ",null,""]}""")]
    public void Should_ReadTheTrimmedTexts_When_AListOrOneStringIsSent(string json) =>
        Assert.That(ReportParameters.Parse(json).TextList("sources"), Is.EqualTo(new[] { "MANUAL" }));

    [TestCase("""{"sources":3}""", "'sources' must be a list")]
    [TestCase("""{"sources":{}}""", "'sources' must be a list")]
    [TestCase("""{"sources":[3]}""", "'sources' must be a list of text values")]
    public void Should_Refuse_When_AListIsNotTexts(string json, string sentence) =>
        Assert.That(
            () => ReportParameters.Parse(json).TextList("sources"),
            Throws.ArgumentException.With.Message.EqualTo(sentence));

    [Test]
    public void Should_RefuseTheWholeList_When_OneIdIsMistyped() =>
        Assert.That(
            () => ReportParameters.Parse($$"""{"planIds":["{{Id}}","nope"]}""").IdList("planIds"),
            Throws.ArgumentException.With.Message.EqualTo("'planIds' contains something that is not a valid id: nope"));

    [TestCase("2026-08-01T10:00:00Z", 10)]
    [TestCase("2026-08-01T12:00:00+02:00", 10)]
    [TestCase("2026-08-01T10:00:00.1234567Z", 10)]
    public void Should_ReadTheInstantInUtc_When_ItCarriesItsOffset(string text, int hour)
    {
        var instant = ReportParameters.Parse($$"""{"from":"{{text}}"}""").OptionalInstant("from");

        Assert.Multiple(() =>
        {
            Assert.That(instant?.Offset, Is.EqualTo(TimeSpan.Zero));
            Assert.That(instant?.Hour, Is.EqualTo(hour));
        });
    }

    [TestCase("2026-08-01")]
    [TestCase("2026-08-01T10:00:00")]
    [TestCase("2026-13-01T10:00:00Z")]
    [TestCase("yesterday")]
    public void Should_Refuse_When_TheInstantIsNotWhole(string text) =>
        Assert.That(
            () => ReportParameters.Parse($$"""{"from":"{{text}}"}""").OptionalInstant("from"),
            Throws.ArgumentException.With.Message.EqualTo("'from' must be an ISO-8601 instant such as 2026-08-01T00:00:00Z"));
}
