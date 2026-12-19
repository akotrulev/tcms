using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The two ends of the verification links, as the wire shows them.</summary>
internal static class VerificationViews
{
    /// <summary>An issue's cases in case-key order, each with what it last did anywhere; nulls for one never run.</summary>
    public static IReadOnlyList<IssueTestCase> LinkedCases(
        IEnumerable<CaseRef> cases, IReadOnlyDictionary<Guid, LastResult> results) =>
        cases
            .OrderBy(known => known.Key, StringComparer.Ordinal)
            .Select(known =>
            {
                var last = results.GetValueOrDefault(known.Id);
                return new IssueTestCase(
                    caseId: known.Id,
                    caseKey: known.Key,
                    lastExecutedAt: Instant.Of(last?.ExecutedAt),
                    lastReleaseVersion: last?.ReleaseVersion,
                    lastResultKind: last?.StatusKind is { } kind ? ContractEnum.Parse<StatusKind>(kind) : null,
                    title: known.Title);
            })
            .ToList();

    /// <summary>The issues each case verifies, in the order of <paramref name="links"/>. A case left with none is not listed.</summary>
    public static IReadOnlyList<CaseVerification> ByCase(
        IEnumerable<(Guid CaseId, Guid IssueId)> links, IReadOnlyDictionary<Guid, IssueRef> issues) =>
        links
            .Where(link => issues.ContainsKey(link.IssueId))
            .GroupBy(link => link.CaseId, link => issues[link.IssueId])
            .Select(byCase => new CaseVerification(byCase.Key, byCase.ToList()))
            .ToList();
}
