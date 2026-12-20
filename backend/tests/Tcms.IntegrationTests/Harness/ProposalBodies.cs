namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The request bodies of the proposal tests (plan 027 Q6). <see cref="Minimal"/> is the smallest body the file endpoint accepts and deliberately not a legal case:
/// it is filed and refused at accept, because whether a proposal is a legal case is answered against the project as it is then. <see cref="Full"/> is also a legal case,
/// so the two differ in exactly the field under test.
/// </summary>
public static class ProposalBodies
{
    public static string Minimal(string title) => Wrap(new CaseBody().With("title", title)).ToJson();

    public static string Full(string title, Guid suiteId) => Wrap(LegalCase(title, suiteId)).ToJson();

    /// <summary>A legal case plus one claim; a null <paramref name="relationship"/> sends no key at all, which proves the default is applied where the link is written.</summary>
    public static string FullVerifying(string title, Guid suiteId, Guid pageId, Guid blockId, string? relationship) =>
        Wrap(LegalCase(title, suiteId)).With("verifies", new[] { Claim(pageId, blockId, relationship) }).ToJson();

    /// <summary>A legal case plus two claims, the second with <paramref name="secondRelationship"/>.</summary>
    public static string FullVerifyingTwice(
        string title, Guid suiteId, Guid pageId, Guid firstBlock, Guid secondBlock, string secondRelationship) =>
        Wrap(LegalCase(title, suiteId))
            .With("verifies", new[] { Claim(pageId, firstBlock, null), Claim(pageId, secondBlock, secondRelationship) })
            .ToJson();

    /// <summary>A case that names a suite nobody holds.</summary>
    public static string NamingASuite(string title, Guid suiteId) =>
        Wrap(new CaseBody().With("title", title).With("suiteId", suiteId.ToString("D"))).ToJson();

    /// <summary>A body whose case claims <paramref name="verdict"/>, plus <paramref name="extra"/> members written after it.</summary>
    public static string Claiming(string title, string verdict, params (string Name, object Value)[] extra)
    {
        var body = Wrap(new CaseBody().With("title", title)).With("verdict", verdict);
        foreach (var (name, value) in extra)
        {
            body.With(name, value);
        }

        return body.ToJson();
    }

    /// <summary>A case with an objective and one step per entry of <paramref name="actions"/>, each carrying its action alone.</summary>
    public static string WithSteps(string title, string? objective, IReadOnlyList<string> actions) =>
        Wrap(
            new CaseBody()
                .With("title", title)
                .With("objective", objective)
                .With("steps", actions.Select(action => new CaseBody().With("action", action)).ToList()))
            .ToJson();

    /// <summary>A reject body: <c>{"note": …}</c>, the note null for an explicit <c>null</c>.</summary>
    public static string Rejection(string? note) => new CaseBody().With("note", note).ToJson();

    /// <summary>A case with a blank title.</summary>
    public static string BlankTitle() => Wrap(new CaseBody().With("title", "   ")).ToJson();

    /// <summary>A claim naming a page and no block.</summary>
    public static string ClaimWithoutBlock(string title, Guid pageId) =>
        Wrap(new CaseBody().With("title", title)).With("verifies", new[] { new CaseBody().With("pageId", pageId.ToString("D")) }).ToJson();

    private static CaseBody Claim(Guid pageId, Guid blockId, string? relationship)
    {
        var claim = new CaseBody().With("pageId", pageId.ToString("D")).With("blockId", blockId.ToString("D"));
        return relationship is null ? claim : claim.With("relationship", relationship);
    }

    private static CaseBody LegalCase(string title, Guid suiteId) =>
        new CaseBody()
            .With("title", title)
            .With("suiteId", suiteId.ToString("D"))
            .With("stepFormat", "STRUCTURED")
            .With("priority", "MEDIUM")
            .With("automationStatus", "MANUAL")
            .With("steps", new[] { new CaseBody().With("action", "Open the order").With("expectedResult", "It opens") });

    private static CaseBody Wrap(CaseBody testCase) => new CaseBody().With("testCase", testCase);
}
