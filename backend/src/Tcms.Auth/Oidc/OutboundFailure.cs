using System.Text.Json;

namespace Tcms.Auth.Oidc;

/// <summary>
/// What a call to a third party can fail with that is the third party's doing — unreachable, refused, too slow, or an
/// unreadable answer — and so becomes the flow's one refusal. Shutdown is never one: it is rethrown.
/// </summary>
internal static class OutboundFailure
{
    public static bool IsOne(Exception failure, CancellationToken cancellationToken) =>
        failure switch
        {
            OperationCanceledException => !cancellationToken.IsCancellationRequested,
            HttpRequestException or JsonException or ArgumentException or InvalidOperationException => true,
            _ => false,
        };
}
