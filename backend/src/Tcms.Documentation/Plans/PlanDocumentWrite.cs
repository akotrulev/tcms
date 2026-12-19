using Tcms.Documentation.Links;
using DocPageView = Tcms.Http.Contract.DocPage;

namespace Tcms.Documentation.Plans;

/// <summary>What adopting or releasing a plan's document came to — the Java <c>PlanDocumentService.Outcome</c>.</summary>
internal abstract record PlanDocumentWrite : LinkOutcome
{
    private PlanDocumentWrite()
    {
    }

    /// <summary>No reachable project, no live plan or page of it, or nothing to release: one bodiless 404 (§6t).</summary>
    internal sealed record NotFound : PlanDocumentWrite;

    internal sealed record Forbidden : PlanDocumentWrite;

    /// <summary>The body names no page.</summary>
    internal sealed record Invalid : PlanDocumentWrite;

    /// <summary>The page changed between the read and the write.</summary>
    internal sealed record Stale : PlanDocumentWrite;

    /// <summary>This plan already has a document, whichever page was offered.</summary>
    internal sealed record AlreadyExists(Guid PageId, string Key) : PlanDocumentWrite;

    /// <summary>The page is another plan's document. <paramref name="PlanKey"/> is null when that plan cannot be named.</summary>
    internal sealed record TakenByAnotherPlan(Guid PlanId, string? PlanKey) : PlanDocumentWrite;

    internal sealed record Linked(DocPageView View) : PlanDocumentWrite
    {
        public override bool Wrote => true;
    }

    internal sealed record Unlinked : PlanDocumentWrite
    {
        public override bool Wrote => true;
    }
}
