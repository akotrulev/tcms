using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.UnitTests.Boards;

[TestFixture]
public sealed class LabelRulesTests
{
    [TestCase(null, "label-1", "name")]
    [TestCase("  ", "label-1", "name")]
    [TestCase("abcdefghijklmnopqrstuvwxyz1234567", "label-1", "name")]
    [TestCase("bug", null, "color")]
    [TestCase("bug", " ", "color")]
    public void Should_NameTheField_When_ItCannotBeStored(string? name, string? color, string field) =>
        Assert.That(LabelRules.Refusal(new LabelInput(color!, name!))?.Errors.Keys, Is.EqualTo(new[] { field }));

    [TestCase("bug")]
    [TestCase("  abcdefghijklmnopqrstuvwxyz123456  ")]
    public void Should_AcceptTheLabel_When_TheTrimmedNameFits(string name) =>
        Assert.That(LabelRules.Refusal(new LabelInput("label-1", name)), Is.Null);

    [TestCase("  web  ", "web")]
    [TestCase("abcdefghijklmnopqrstuvwxyzABCDEF", "abcdefghijklmnopqrstuvwxyzABCDEF")]
    [TestCase("abcdefghijklmnopqrstuvwxyzABCDEFGH", "abcdefghijklmnopqrstuvwxyzABCDEF")]
    public void Should_TrimAndCut_When_ALabelIsImported(string sent, string stored) =>
        Assert.That(LabelRules.ImportedName(sent), Is.EqualTo(stored));
}
