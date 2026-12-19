using Tcms.Http.Contract;
using Tcms.Repository.Conditions;

namespace Tcms.Repository.UnitTests.Conditions;

/// <summary>The library's filter: a <c>LIKE</c> over the lower-cased title with its three metacharacters escaped, and the roles a type offers.</summary>
[TestFixture]
public sealed class ConditionQueryTests
{
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_MatchEverything_When_TheFragmentIsAbsentOrBlank(string? q) =>
        Assert.That(new ConditionQuery(q, null).Needle, Is.EqualTo("%"), "?q= arrives whenever the search box is cleared");

    [TestCase("BILLING", "%billing%")]
    [TestCase("  Log ", "%log%")]
    [TestCase("100%", "%100\\%%")]
    [TestCase("user_account", "%user\\_account%")]
    [TestCase("a\\b", "%a\\\\b%")]
    public void Should_LowerCaseAndEscapeTheFragment_When_ItIsSearched(string q, string needle) =>
        Assert.That(new ConditionQuery(q, null).Needle, Is.EqualTo(needle));

    [Test]
    public void Should_TrimTheFragmentItReports() =>
        Assert.That(new ConditionQuery("  x ", null).Q, Is.EqualTo("x"));

    [Test]
    public void Should_OfferBothWithEitherSpecificRole_And_OnlyBothForBoth()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new ConditionQuery(null, null).Types, Is.EquivalentTo(new[] { "PRE", "POST", "BOTH" }), "no opinion is all three, never an empty IN ()");
            Assert.That(new ConditionQuery(null, ConditionType.PRE).Types, Is.EquivalentTo(new[] { "PRE", "BOTH" }));
            Assert.That(new ConditionQuery(null, ConditionType.POST).Types, Is.EquivalentTo(new[] { "POST", "BOTH" }));
            Assert.That(new ConditionQuery(null, ConditionType.BOTH).Types, Is.EqualTo(new[] { "BOTH" }));
        });
    }

    [Test]
    public void Should_RefuseARoleTheContractDoesNotList() =>
        Assert.That(() => ConditionQuery.Matching((ConditionType)99), Throws.InstanceOf<ArgumentOutOfRangeException>());
}
