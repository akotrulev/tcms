using Tcms.Tracker.Releases.Runbooks;

namespace Tcms.Tracker.UnitTests.Releases.Runbooks;

/// <summary>
/// Plan 045 §2: which lines of a sheet entry are checks and what each is called. The ids are the literals of the test cases'
/// table W-CL, computed once with <c>shasum -a 256</c>.
/// </summary>
[TestFixture]
public sealed class CheckLinesTests
{
    private const string Approver = "A refund above 500.00 EUR needs a second approver.";
    private const string ApproverId = "fd8f3dcd8c2aaf51";
    private const string LateId = "747a16eb455f62c6";

    private static IEnumerable<string> Ids(string body) => CheckLines.Read(body).Select(check => check.CheckId);

    private static IEnumerable<string> Texts(string body) => CheckLines.Read(body).Select(check => check.Text);

    [TestCase("- A refund above 500.00 EUR needs a second approver.")]
    [TestCase("* a refund above 500.00 eur needs a second approver")]
    [TestCase("1. A Refund Above 500.00 EUR Needs A Second Approver;")]
    [TestCase("+ A REFUND ABOVE 500.00 EUR NEEDS A SECOND APPROVER:")]
    [TestCase("- [x] A refund  above 500.00 EUR needs a second   approver")]
    [TestCase("12) [ ] A refund above 500.00 EUR needs a second approver .")]
    [TestCase("[X] A refund above 500.00 EUR needs a second approver")]
    [TestCase("A refund above 500.00 EUR needs a second approver")]
    public void Should_NameALineTheSame_When_OnlyItsMarkerCaseSpacingOrClosingPunctuationDiffer(string line) =>
        Assert.That(Ids("## Check\n" + line), Is.EqualTo(new[] { ApproverId }));

    [TestCase("A refund above 500.00 EUR needs a second signature.", "9e0d0ee793bf04e8")]
    [TestCase("A refund is refused 31 days after payment.", LateId)]
    [TestCase("A refund is refused 30 days after payment.", "76e8755d3ff5a126")]
    public void Should_NameALineAfresh_When_ItsWordsDiffer(string line, string checkId) =>
        Assert.That(Ids("## Check\n- " + line), Is.EqualTo(new[] { checkId }));

    [Test]
    public void Should_KeepTheTextAsWritten_When_TheMarkerAndCheckboxAreRemoved() =>
        Assert.That(Texts("## Check\n- [ ]  Staff see  the list. (criterion)  "), Is.EqualTo(new[] { "Staff see  the list. (criterion)" }));

    [Test]
    public void Should_BeOneCheckWithTheFirstText_When_LinesAreEqual() =>
        Assert.That(Texts($"## Check\n- {Approver}\n* {Approver.ToUpperInvariant()}"), Is.EqualTo(new[] { Approver }));

    [TestCase("## Check")]
    [TestCase("# check")]
    [TestCase("### **Check**")]
    [TestCase("## Check:")]
    [TestCase("## Check ##")]
    [TestCase("**Check**")]
    [TestCase("**Check:**")]
    [TestCase("**Check**:")]
    public void Should_FindTheSection_When_TheHeadingIsWritten(string heading) =>
        Assert.That(Ids($"{heading}\r\n\r\n- {Approver}\r\n"), Is.EqualTo(new[] { ApproverId }));

    [TestCase("## Checks")]
    [TestCase("## Check the totals")]
    [TestCase("Check")]
    [TestCase("- Check")]
    public void Should_FindNoChecks_When_NoHeadingIsCheck(string heading) =>
        Assert.That(CheckLines.Read($"{heading}\n- {Approver}"), Is.Empty);

    [TestCase("## Check", "## Where to see it")]
    [TestCase("## Check", "#")]
    [TestCase("**Check**", "**Where to see it**")]
    [TestCase("**Check**", "## Where to see it")]
    public void Should_StopAtTheNextHeading_When_AnotherSectionFollows(string heading, string next) =>
        Assert.That(
            Texts($"## Was\nNot a check.\n{heading}\n- {Approver}\n{next}\n1. Open Payments."), Is.EqualTo(new[] { Approver }));

    [TestCase("**Important**")]
    [TestCase("#123 stays fixed.")]
    public void Should_KeepTheLine_When_ItIsNoHeadingOfAHashSection(string line) =>
        Assert.That(Texts($"## Check\n{line}\n- {Approver}"), Is.EqualTo(new[] { line, Approver }));

    [TestCase("## Check\n## Where to see it\n1. Open Payouts.")]
    [TestCase("## Check\n-\n- [ ]\n1.\n...\n")]
    [TestCase("")]
    public void Should_FindNoChecks_When_NothingIsWrittenUnderTheHeading(string body) => Assert.That(CheckLines.Read(body), Is.Empty);
}
