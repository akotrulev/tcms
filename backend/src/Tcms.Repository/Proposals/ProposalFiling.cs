namespace Tcms.Repository.Proposals;

/// <summary>
/// What can be judged about a proposal without the project's state — the Java <c>AiProposalService.validate</c>. Everything else waits for accept,
/// where it is judged once, against the project as it then is: a proposal can be filed that cannot be accepted, and the reviewer finds out
/// with the fix in the field errors, where refusing at filing would throw away an agent's whole batch because one suite was renamed.
/// </summary>
internal static class ProposalFiling
{
    /// <summary>The longest <c>Idempotency-Key</c> stored; the same cap every create endpoint carries.</summary>
    public const int MaxIdempotencyKey = 200;

    /// <summary>The ceiling on one proposal, serialized, in bytes: nothing prunes this table and the caller is a program.</summary>
    public const int MaxPayloadBytes = 256 * 1024;

    /// <summary>
    /// The three relationships a claim may make. A copy of the documentation module's, which this module may not reference. This one set is judged
    /// at filing because a vocabulary of three fixed words cannot have moved by accept time, unlike the block a claim names.
    /// </summary>
    private static readonly HashSet<string> Relationships = new(["VERIFIES", "DERIVED_FROM", "REFERENCES"], StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Validate(AiProposalBody? request)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (request?.TestCase is not { } testCase)
        {
            errors["testCase"] = ["Send the proposed test case."];
            return errors;
        }

        var verifies = request.Verifies ?? [];
        for (var index = 0; index < verifies.Count; index++)
        {
            var claim = verifies[index];
            if (claim?.PageId is null)
            {
                errors[$"verifies[{index}].pageId"] = ["Name the documentation page the block is on."];
            }

            if (claim?.BlockId is null)
            {
                errors[$"verifies[{index}].blockId"] = ["Name the block this case verifies."];
            }

            if (claim?.Relationship is { } relationship && !Relationships.Contains(relationship.Trim().ToUpperInvariant()))
            {
                errors[$"verifies[{index}].relationship"] = ["Choose a relationship: VERIFIES, DERIVED_FROM or REFERENCES."];
            }
        }

        if (string.IsNullOrWhiteSpace(testCase.Title))
        {
            errors["testCase.title"] = ["A proposal needs a title."];
        }

        return errors;
    }

    /// <summary>The claims as stored: complete by now, since <see cref="Validate"/> refused any without a page or a block.</summary>
    public static IReadOnlyList<ProposalClaim> ClaimsOf(AiProposalBody request) =>
        [.. (request.Verifies ?? []).Select(claim => new ProposalClaim(claim!.PageId!.Value, claim.BlockId!.Value, claim.Relationship))];
}
