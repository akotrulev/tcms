using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary><c>PackEntryInput</c> and <c>PackWriteInput</c> member by member: an optional member that is not given is left off the wire.</summary>
public static class PackWriteBodies
{
    /// <summary>The entry the scripted writer saves: the test cases' worked example W-5.</summary>
    public const string Sheet =
        """
        ## Was
        Refunds were made by hand in the bank portal.
        ## Now
        Support refunds a card payment from the payment page.
        ## Example
        Payment 812.50 EUR, refund 512.00 EUR: a second approver confirms.
        ## Check
        - A refund above 500.00 EUR needs a second approver. (criterion)
        - A refund is refused 31 days after payment. (criterion)
        ## Where to see it
        1. Open Payments, open the payment, choose Refund.
        """;

    public const string Question = "Is a refund of exactly 500.00 EUR approved by one person?";

    public const string Assumption = "Yes, one approver is enough.";

    /// <summary>A job's write: <see cref="Sheet"/> with its open question, from the material it read.</summary>
    public static CaseBody Written(string materialVersion) =>
        new CaseBody()
            .With("body", Sheet)
            .With("questions", new[] { new CaseBody().With("question", Question).With("assume", Assumption) })
            .With("evidenceOnly", false)
            .With("materialVersion", materialVersion);

    /// <summary>A first write with no open question.</summary>
    public static CaseBody Entry(string body) =>
        new CaseBody().With("body", body).With("questions", Array.Empty<CaseBody>()).With("evidenceOnly", false);

    /// <summary>Write every part that has something missing or marked.</summary>
    public static CaseBody EveryPart() => new();

    public static CaseBody OnePart(Guid areaId, int part) => new CaseBody().With("areaId", areaId).With("part", part);

    /// <summary>Redraft every entry of the part that is not held.</summary>
    public static CaseBody RedraftPart(Guid areaId, int part) => OnePart(areaId, part).With("redraft", true);

    /// <summary>Redraft these issues' entries, held ones included.</summary>
    public static CaseBody Keys(params string[] keys) => new CaseBody().With("keys", keys);
}
