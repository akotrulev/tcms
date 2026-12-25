using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Tracker.Releases.Changes;

namespace Tcms.Tracker.Releases.Proof;

/// <summary>
/// <c>/releases/{releaseId}/proof</c> and <c>…/changes</c> (plan 051), both <c>project:read</c>. A release the caller cannot
/// read is a bodiless 404, never a 403.
/// </summary>
public static class ReleaseProofEndpoints
{
    public static RouteGroupBuilder MapReleaseProofEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/releases/{releaseId}/proof", ProofAsync);
        api.MapGet("/releases/{releaseId}/changes", ChangesAsync);
        return api;
    }

    internal static async Task<IResult> ProofAsync(
        Guid releaseId, HttpContext http, ReleaseProofService proofs, CancellationToken cancellationToken) =>
        await proofs.ReadAsync(http.User.UserId(), releaseId, cancellationToken) is { } proof
            ? Results.Ok(proof)
            : Results.NotFound();

    internal static async Task<IResult> ChangesAsync(
        Guid releaseId, HttpContext http, ReleaseChangesService changes, CancellationToken cancellationToken) =>
        await changes.ReadAsync(http.User.UserId(), releaseId, cancellationToken) is { } read
            ? Results.Ok(read)
            : Results.NotFound();
}
