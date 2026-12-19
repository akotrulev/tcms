using Tcms.Execution.Ingestion;
using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Ingestion;

/// <summary>
/// The four report parsers — the Java <c>ReportParserTest</c>. The assertions this class exists for are the all-green ones: the
/// shapes that, read carelessly, report a failing suite as passing.
/// </summary>
[TestFixture]
public sealed class ReportParserTests
{
    private static readonly JUnitReportParser JUnit = new();
    private static readonly TestNgReportParser TestNg = new();
    private static readonly AllureReportParser Allure = new();
    private static readonly CucumberReportParser Cucumber = new();

    private const string ExternalEntity = """
        <?xml version="1.0"?>
        <!DOCTYPE t [<!ENTITY x SYSTEM "file:///etc/passwd">]>
        <testsuite name="s"><testcase classname="c" name="&x;"/></testsuite>
        """;

    private const string EntityExpansion = """
        <?xml version="1.0"?>
        <!DOCTYPE t [<!ENTITY a "xx"><!ENTITY b "&a;&a;&a;&a;&a;">]>
        <testsuite name="s"><testcase classname="c" name="&b;"/></testsuite>
        """;

    [Test]
    public void Should_ReadAPassFromTheAbsenceOfChildren_When_ACaseSaysNothing()
    {
        var results = JUnit.Parse("""
            <testsuite name="s">
              <testcase classname="com.x.OrderTest" name="cancels" time="0.42"/>
            </testsuite>
            """);

        Assert.That(results, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(results[0].Outcome, Is.EqualTo(IngestedOutcome.PASSED));
            Assert.That(results[0].FullName, Is.EqualTo("com.x.OrderTest#cancels"));
            Assert.That(results[0].DurationMs, Is.EqualTo(420));
        });
    }

    [Test]
    public void Should_LetFailureWinOverError_When_ACaseCarriesBoth()
    {
        var results = JUnit.Parse("""
            <testsuites>
              <testsuite name="s">
                <testcase classname="c" name="failed"><failure message="expected 3"/></testcase>
                <testcase classname="c" name="errored"><error message="boom"/></testcase>
                <testcase classname="c" name="skipped"><skipped/></testcase>
                <testcase classname="c" name="both">
                  <failure message="assertion"/><error message="teardown"/>
                </testcase>
              </testsuite>
            </testsuites>
            """);

        Assert.Multiple(() =>
        {
            Assert.That(
                results.Select(result => result.Outcome),
                Is.EqualTo(new[] { IngestedOutcome.FAILED, IngestedOutcome.ERRORED, IngestedOutcome.SKIPPED, IngestedOutcome.FAILED }));
            Assert.That(results[0].Message, Is.EqualTo("expected 3"));
        });
    }

    [Test]
    public void Should_NotAttributeASuiteErrorToACase_When_TheSuiteCarriesOne()
    {
        var results = JUnit.Parse("""
            <testsuite name="outer">
              <error message="the suite could not start"/>
              <testcase classname="c" name="a"/>
            </testsuite>
            """);

        Assert.That(results.Select(result => result.Outcome), Is.EqualTo(new[] { IngestedOutcome.PASSED }));
    }

    [TestCase("<testng-results><suite><test/></suite></testng-results>")]
    [TestCase("<!DOCTYPE testsuite><testsuite><testcase name=\"a\"/></testsuite>")]
    [TestCase("not xml at all <<<")]
    [TestCase("")]
    [TestCase(ExternalEntity)]
    [TestCase(EntityExpansion)]
    public void Should_RefuseTheReport_When_ItIsNoReadableJUnitDocument(string report) =>
        Assert.That(() => JUnit.Parse(report), Throws.TypeOf<MalformedReportException>());

    [TestCase("<testsuite name=\"s\"/>")]
    [TestCase(ExternalEntity)]
    public void Should_RefuseTheReport_When_ItIsNoReadableTestNgDocument(string report) =>
        Assert.That(() => TestNg.Parse(report), Throws.TypeOf<MalformedReportException>());

    [Test]
    public void Should_ReadTheReport_When_ItOpensWithAByteOrderMarkAndDeclaresAnotherEncoding()
    {
        var results = JUnit.Parse(
            "\uFEFF<?xml version=\"1.0\" encoding=\"windows-1252\"?><testsuite><testcase name=\"é\"/></testsuite>");

        Assert.That(results.Select(result => result.Name), Is.EqualTo(new[] { "é" }));
    }

    [TestCase("1.5", 1500L)]
    [TestCase("0.0005", 1L)]
    [TestCase("1,5", null)]
    [TestCase("NaN", null)]
    [TestCase("Infinity", null)]
    public void Should_ReadSecondsAsMilliseconds_When_JUnitCarriesATime(string time, long? expected)
    {
        var results = JUnit.Parse($"<testsuite><testcase name=\"a\" time=\"{time}\"/></testsuite>");

        Assert.That(results[0].DurationMs, Is.EqualTo(expected));
    }

    [TestCase("<failure message=\"m\">m and the stack</failure>", "m")]
    [TestCase("<failure message=\"m\">stack</failure>", "m\nstack")]
    [TestCase("<failure> only a body </failure>", "only a body")]
    [TestCase("<failure message=\" \"/>", null)]
    public void Should_JoinTheAttributeAndTheBody_When_AFailureSpeaks(string failure, string? expected)
    {
        var results = JUnit.Parse($"<testsuite><testcase name=\"a\">{failure}</testcase><testcase/></testsuite>");

        Assert.That(results.Select(result => result.Message), Is.EqualTo(new[] { expected }));
    }

    [Test]
    public void Should_TakeTheClassFromTheAncestor_When_TestNgClassesInterleave()
    {
        var results = TestNg.Parse("""
            <testng-results><suite><test>
              <class name="com.x.A">
                <test-method status="PASS" name="one" duration-ms="12" is-config="false"/>
              </class>
              <class name="com.x.B">
                <test-method status="FAIL" name="two" duration-ms="34" is-config="false">
                  <exception class="java.lang.AssertionError">
                    <message>expected 3</message>
                  </exception>
                </test-method>
              </class>
            </test></suite></testng-results>
            """);

        Assert.Multiple(() =>
        {
            Assert.That(results.Select(result => result.FullName), Is.EqualTo(new[] { "com.x.A#one", "com.x.B#two" }));
            Assert.That(results[1].Message, Is.EqualTo("expected 3"));
            Assert.That(results[1].DurationMs, Is.EqualTo(34));
        });
    }

    [Test]
    public void Should_DropTheMethod_When_ItIsConfiguration()
    {
        var results = TestNg.Parse("""
            <testng-results><suite><test><class name="c">
              <test-method status="FAIL" name="setUp" is-config="TRUE"/>
              <test-method status="PASS" name="realTest" is-config="false"/>
              <test-method status="PASS"/>
            </class></test></suite></testng-results>
            """);

        Assert.That(results.Select(result => result.Name), Is.EqualTo(new[] { "realTest" }));
    }

    [Test]
    public void Should_NotReadAPass_When_TheTestNgStatusIsUnknownOrAbsent()
    {
        var results = TestNg.Parse("""
            <testng-results><suite><test><class name="c">
              <test-method name="a" status="WHAT"/>
              <test-method name="b" duration-ms="soon"><exception><message/>the stack</exception></test-method>
              <test-method name="s" status="SKIP"/>
            </class></test></suite></testng-results>
            """);

        Assert.Multiple(() =>
        {
            Assert.That(
                results.Select(result => result.Outcome),
                Is.EqualTo(new[] { IngestedOutcome.ERRORED, IngestedOutcome.ERRORED, IngestedOutcome.SKIPPED }));
            Assert.That(results[1].Message, Is.EqualTo("the stack"));
            Assert.That(results[1].DurationMs, Is.Null);
        });
    }

    [Test]
    public void Should_TakeTheClassFromTheLabel_When_AllureNamesOne()
    {
        var results = Allure.Parse("""
            [{"name":"cancels[EUR, 3]","fullName":"com.x.OrderTest.cancels[EUR, 3]",
              "status":"failed","start":1690000000000,"stop":1690000000420,
              "statusDetails":{"message":"expected 3","trace":"at x"},
              "labels":[{"name":"testClass","value":"com.x.OrderTest"}]}]
            """);

        Assert.That(results, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(results[0].ClassName, Is.EqualTo("com.x.OrderTest"));
            Assert.That(results[0].FullName, Is.EqualTo("com.x.OrderTest#cancels[EUR, 3]"));
            Assert.That(results[0].Outcome, Is.EqualTo(IngestedOutcome.FAILED));
            Assert.That(results[0].DurationMs, Is.EqualTo(420));
            Assert.That(results[0].Message, Is.EqualTo("expected 3\nat x"));
        });
    }

    [TestCase("""{"name":"a","status":"broken"}""", IngestedOutcome.ERRORED)]
    [TestCase("""[{"name":"a","status":"unknown"}]""", IngestedOutcome.ERRORED)]
    [TestCase("""[{"name":"a"}]""", IngestedOutcome.ERRORED)]
    [TestCase("""[{"fullName":"a","status":"Passed"}]""", IngestedOutcome.PASSED)]
    [TestCase("""[{"name":"a","status":"skipped"}, {"status":"failed"}, 7]""", IngestedOutcome.SKIPPED)]
    public void Should_ReadOneResult_When_AllureSendsAnObjectOrAnArray(string report, IngestedOutcome expected) =>
        Assert.That(Allure.Parse(report).Select(result => result.Outcome), Is.EqualTo(new[] { expected }));

    [TestCase("""[{"name":"a","stop":1690000000000}]""")]
    [TestCase("""[{"name":"a","start":5,"stop":4}]""")]
    [TestCase("""[{"name":"a","start":"5","stop":9}]""")]
    public void Should_RecordNoDuration_When_AllureHasHalfOfOne(string report) =>
        Assert.That(Allure.Parse(report)[0].DurationMs, Is.Null);

    [TestCase("""{"other":1}""")]
    [TestCase("12")]
    [TestCase("[{")]
    [TestCase("""[{"name":"a\u0000b"}]""")]
    [TestCase("""[{"name":"a\ud800"}]""")]
    public void Should_RefuseTheReport_When_ItIsNoReadableAllureDocument(string report) =>
        Assert.That(() => Allure.Parse(report), Throws.TypeOf<MalformedReportException>());

    [Test]
    public void Should_FailTheScenario_When_AStepFailsMidWay()
    {
        var results = Cucumber.Parse("""
            [{"name":"Orders","elements":[
              {"type":"scenario","name":"Cancel an order","steps":[
                {"keyword":"Given ","name":"an order","result":{"status":"passed","duration":1000000}},
                {"keyword":"When ","name":"I cancel","result":{"status":"failed","duration":2000000,
                 "error_message":"expected 3"}},
                {"keyword":"Then ","name":"it is cancelled","result":{"status":"skipped"}}]}]}]
            """);

        Assert.That(results, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(results[0].Outcome, Is.EqualTo(IngestedOutcome.FAILED));
            Assert.That(results[0].FullName, Is.EqualTo("Orders#Cancel an order"));
            Assert.That(results[0].DurationMs, Is.EqualTo(3));
            Assert.That(results[0].Message, Is.EqualTo("When I cancel: expected 3"));
        });
    }

    [Test]
    public void Should_DropBackgroundsAndCreditNoPass_When_GlueIsMissingOrThereAreNoSteps()
    {
        var results = Cucumber.Parse("""
            [{"uri":"orders.feature","elements":[
              {"type":"background","name":"setup","steps":[{"result":{"status":"failed","error_message":"db down"}}]},
              {"type":"scenario","name":"No glue","steps":[{"result":{"status":"undefined","error_message":"no glue"}}]},
              {"name":"Empty","steps":[]},
              {"type":"scenario"}]}]
            """);

        Assert.Multiple(() =>
        {
            Assert.That(results.Select(result => result.FullName), Is.EqualTo(new[] { "orders.feature#No glue", "orders.feature#Empty" }));
            Assert.That(
                results.Select(result => result.Outcome), Is.EqualTo(new[] { IngestedOutcome.ERRORED, IngestedOutcome.SKIPPED }));
            Assert.That(results[0].Message, Is.EqualTo("no glue"));
        });
    }

    [Test]
    public void Should_RefuseTheReport_When_CucumberSendsNoArray() =>
        Assert.That(() => Cucumber.Parse("""{"elements":[]}"""), Throws.TypeOf<MalformedReportException>());

    [Test]
    public void Should_NormaliseCaseAndSpacingOnly_When_ANameIsStored()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                IngestedResult.Normalize("  com.X.OrderTest#Cancels   An\tOrder "), Is.EqualTo("com.x.ordertest#cancels an order"));
            Assert.That(IngestedResult.Normalize("Order#cancel"), Is.Not.EqualTo(IngestedResult.Normalize("Order cancel")));
            Assert.That(IngestedResult.Normalize("a\u00A0b"), Is.EqualTo("a\u00A0b"));
        });
    }

    [Test]
    public void Should_BeTheBareName_When_AResultHasNoClass()
    {
        var result = new IngestedResult(null, "Cancels An Order", IngestedOutcome.PASSED, null, null);

        Assert.Multiple(() =>
        {
            Assert.That(result.FullName, Is.EqualTo("Cancels An Order"));
            Assert.That(result.NormalizedName, Is.EqualTo("cancels an order"));
        });
    }
}
