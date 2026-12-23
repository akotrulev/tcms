using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;

namespace Tcms.Repository.Proposals;

/// <summary>
/// What can be judged about a proposal without the project's state — the Java <c>AiProposalService.validate</c>. Everything else waits for accept,
/// where it is judged once, against the project as it then is: a proposal can be filed that cannot be accepted, and the reviewer finds out
/// with the fix in the field errors, where refusing at filing would throw away an agent's whole batch because one suite was renamed.
/// A proposal for an issue (plan 047) also has two rules over what that issue already holds, judged on rows the caller read.
/// </summary>
internal static class ProposalFiling
{
    /// <summary>The longest <c>Idempotency-Key</c> stored; the same cap every create endpoint carries.</summary>
    public const int MaxIdempotencyKey = 200;

    /// <summary>The ceiling on one proposal, serialized, in bytes: nothing prunes this table and the caller is a program.</summary>
    public const int MaxPayloadBytes = 256 * 1024;

    /// <summary>The longest <c>reason</c> stored, trimmed.</summary>
    public const int MaxReason = 500;

    /// <summary>The most proposals one issue may have waiting for a decision.</summary>
    public const int MaxWaitingPerIssue = 10;

    /// <summary>
    /// The three relationships a claim may make. A copy of the documentation module's, which this module may not reference. This one set is judged
    /// at filing because a vocabulary of three fixed words cannot have moved by accept time, unlike the block a claim names.
    /// </summary>
    private static readonly HashSet<string> Relationships = new(["VERIFIES", "DERIVED_FROM", "REFERENCES"], StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Validate(AiProposalBody? request)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (request?.Reason is { } reason
            && (reason.Trim() is not { Length: > 0 and <= MaxReason } || reason.Contains('\0', StringComparison.Ordinal)))
        {
            errors["reason"] = [$"Say why the case is proposed in 1 to {MaxReason} characters, or leave the reason out."];
        }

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

    /// <summary>
    /// Why <paramref name="title"/> may not be proposed for an issue holding <paramref name="standing"/>, or null when it may: the
    /// title is one already waiting or rejected, compared trimmed and whatever its case, or the issue has its fill waiting.
    /// </summary>
    public static ProposalWrite? Refusal(string title, IReadOnlyList<ProposalStanding> standing)
    {
        var wanted = title.Trim();
        if (standing.Any(held => held.Status is AiProposal.Pending or AiProposal.Rejected
                && string.Equals(held.Title.Trim(), wanted, StringComparison.OrdinalIgnoreCase)))
        {
            return new ProposalWrite.AlreadyProposed();
        }

        return standing.Count(held => held.Status == AiProposal.Pending) >= MaxWaitingPerIssue
            ? new ProposalWrite.TooMany()
            : null;
    }

    /// <summary>
    /// The case with the issue's area added when it names no value of that dimension. Unchanged when the issue has no area, or
    /// its area is not one a case of the project may take.
    /// </summary>
    public static CaseRequest WithArea(CaseRequest testCase, Guid? areaId, ClassificationVocabulary vocabulary)
    {
        if (areaId is not { } area || vocabulary.DimensionOf(area) is not { } dimension)
        {
            return testCase;
        }

        var named = testCase.ClassificationValueIds ?? [];
        return named.Any(value => value is { } id && vocabulary.DimensionOf(id) == dimension)
            ? testCase
            : testCase with { ClassificationValueIds = [.. named, area] };
    }

    /// <summary>The claims as stored: complete by now, since <see cref="Validate"/> refused any without a page or a block.</summary>
    public static IReadOnlyList<ProposalClaim> ClaimsOf(AiProposalBody request) =>
        [.. (request.Verifies ?? []).Select(claim => new ProposalClaim(claim!.PageId!.Value, claim.BlockId!.Value, claim.Relationship))];
}

/// <summary>One proposal an issue already has, as far as filing another one asks.</summary>
internal sealed record ProposalStanding(string Title, string Status);
