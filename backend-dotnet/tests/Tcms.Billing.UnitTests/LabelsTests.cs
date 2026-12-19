using Tcms.Http.Contract;

namespace Tcms.Billing.UnitTests;

/// <summary>What a rung applies to, in the words the card shows.</summary>
[TestFixture]
public sealed class LabelsTests
{
    private static readonly Guid Known = new("50009000-0000-4000-8000-000000000001");
    private static readonly Guid Unknown = new("50009000-0000-4000-8000-000000000002");

    private static readonly Labels Resolved = new(
        new Dictionary<Guid, UserRef> { [Known] = new(null, "Mira Sund", "mira@example.test", Known) },
        new Dictionary<Guid, string> { [Known] = "Test Lead" });

    [TestCase(RateCardScope.PERSON, true, "Mira Sund")]
    [TestCase(RateCardScope.PERSON, false, "Unknown")]
    [TestCase(RateCardScope.ROLE, true, "Test Lead")]
    [TestCase(RateCardScope.ROLE, false, "Unknown")]
    [TestCase(RateCardScope.ALL_ROLES, false, "All roles")]
    public void Should_NameWhatTheRungAppliesTo_When_ItIsResolved(RateCardScope scope, bool known, string label)
    {
        var id = known ? Known : Unknown;

        Assert.That(Resolved.Of(scope, id, id), Is.EqualTo(label));
    }
}
