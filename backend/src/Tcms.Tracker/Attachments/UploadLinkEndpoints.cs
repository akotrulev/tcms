using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Storage;
using UploadLinkView = Tcms.Http.Contract.UploadLink;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// <c>POST /issues/{key}/upload-links</c> and <c>POST /projects/{projectId}/upload-links</c> issue a link; <c>PUT /upload-links/{token}</c> takes its one file with no session
/// (plan 035 §2). The token is a credential: <c>Tcms.Auth</c> lets the <c>PUT</c> through and keeps the path out of its
/// logs and spans.
/// </summary>
public static class UploadLinkEndpoints
{
    private const string NameHeader = "X-Filename";

    public static RouteGroupBuilder MapUploadLinkEndpoints(this RouteGroupBuilder api, StorageOptions limits)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/issues/{key}/upload-links", IssueAsync);
        api.MapPost("/projects/{projectId}/upload-links", IssueForProjectAsync);
        api.MapPut("/upload-links/{token}", RedeemAsync).AllowAnonymous().WithUploadLimits(limits);
        return api;
    }

    internal static async Task<IResult> IssueAsync(
        string key, HttpContext http, UploadLinkService links, CancellationToken cancellationToken) =>
        Answer(await links.IssueAsync(http.User.UserId(), key, cancellationToken));

    internal static async Task<IResult> IssueForProjectAsync(
        Guid projectId, HttpContext http, UploadLinkService links, CancellationToken cancellationToken) =>
        Answer(await links.IssueForProjectAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> RedeemAsync(
        string token, HttpContext http, UploadLinkRedeemer links, CancellationToken cancellationToken)
    {
        var request = http.Request;
        var sent = new SentFile(request.Headers[NameHeader], request.ContentType, request.ContentLength, request.Body);
        return Answer(await links.RedeemAsync(token, sent, cancellationToken));
    }

    internal static IResult Answer(TrackerGate<UploadLinkView> gate) => gate switch
    {
        TrackerGate<UploadLinkView>.Allowed issued => Results.Created((string?)null, issued.Value),
        TrackerGate<UploadLinkView>.Denied =>
            ProblemResults.Forbidden("You do not have permission to add files to issues in this project."),
        _ => Results.NotFound(),
    };

    internal static IResult Answer(LinkRedemption redemption) => redemption switch
    {
        LinkRedemption.Stored stored => Results.Created((string?)null, stored.View),
        LinkRedemption.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        LinkRedemption.TooLarge => UploadEndpoints.TooLarge(),
        LinkRedemption.Expired => ProblemResults.LinkExpired(),
        LinkRedemption.Forbidden =>
            ProblemResults.Forbidden("Whoever issued this link may no longer add files to issues in this project."),
        _ => Results.NotFound(),
    };
}
