using Microsoft.AspNetCore.Http;
using Tcms.Http;

namespace Tcms.Documentation.Links;

internal static class LinkResults
{
    /// <summary>The failure half of every link write. A success reaching it is a call site that routed wrongly.</summary>
    /// <param name="action">What the caller was trying to do, in the words of the 403; never a permission key.</param>
    public static IResult Refusal<TView>(LinkWrite<TView> outcome, string action) => outcome switch
    {
        LinkWrite<TView>.NotFound => Results.NotFound(),
        LinkWrite<TView>.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        LinkWrite<TView>.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        LinkWrite<TView>.Stale => ProblemResults.Stale("page"),
        _ => throw new InvalidOperationException($"A {outcome.Name} link write was mapped as a problem."),
    };
}
