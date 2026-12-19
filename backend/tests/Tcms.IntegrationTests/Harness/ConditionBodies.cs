namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The request bodies of the condition tests (plan 027 Q6), written member by member over <see cref="CaseBody"/>: the writers' own <c>{title, type, body}</c>, and
/// the case save that attaches and declines conditions. The case endpoint takes the whole editable set on every save and reads an absent
/// <c>preconditions</c>, <c>postconditions</c> or <c>declinedConditionIds</c> as "leave it alone", an empty one as "clear it".
/// </summary>
public static class ConditionBodies
{
    public static CaseBody Of(string title, string type, IReadOnlyList<string> lines) =>
        new CaseBody().With("title", title).With("type", type).With("body", lines);

    /// <summary>Every member but the title and the type, which a create must refuse as field errors rather than default.</summary>
    public static CaseBody BodyOnly(IReadOnlyList<string> lines) => new CaseBody().With("body", lines);

    /// <summary>
    /// A full editable case filed in <paramref name="suiteId"/> carrying <paramref name="preconditions"/> and <paramref name="postconditions"/> as references; a null list
    /// leaves its member out of the body.
    /// </summary>
    public static CaseBody Attaching(Guid suiteId, IReadOnlyList<Guid>? preconditions, IReadOnlyList<Guid>? postconditions)
    {
        var body = Save("Refund a settled payment", suiteId);
        if (preconditions is not null)
        {
            body.With("preconditions", References(preconditions));
        }

        if (postconditions is not null)
        {
            body.With("postconditions", References(postconditions));
        }

        return body;
    }

    /// <summary>The same save with one precondition that carries an inline body instead of a reference.</summary>
    public static CaseBody AttachingInline(Guid suiteId, string line) =>
        Save("Refund a settled payment", suiteId)
            .With("preconditions", new[] { new CaseBody().With("inlineBody", new[] { line }) })
            .With("postconditions", Array.Empty<CaseBody>());

    /// <summary>
    /// The decline case's editable set, filed in <paramref name="suiteId"/>, both condition lists sent empty so a decline is the only thing that varies between two calls;
    /// a null <paramref name="declined"/> leaves <c>declinedConditionIds</c> off entirely, the shape a bulk action reconstructs.
    /// </summary>
    public static CaseBody Declining(Guid suiteId, IReadOnlyList<Guid>? declined)
    {
        var body = Save("Check out as a guest", suiteId)
            .With("preconditions", Array.Empty<CaseBody>())
            .With("postconditions", Array.Empty<CaseBody>());
        return declined is null ? body : body.With("declinedConditionIds", declined.Select(id => id.ToString("D")).ToList());
    }

    private static CaseBody Save(string title, Guid suiteId) =>
        new CaseBody()
            .With("title", title)
            .With("suiteId", suiteId.ToString("D"))
            .With("stepFormat", "STRUCTURED")
            .With("priority", "MEDIUM")
            .With("automationStatus", "MANUAL")
            .With("steps", new[] { CaseBody.Step(null, "Do the thing").With("expectedResult", "It happened") });

    private static List<CaseBody> References(IReadOnlyList<Guid> ids) =>
        ids.Select(id => new CaseBody().With("conditionId", id.ToString("D"))).ToList();
}
