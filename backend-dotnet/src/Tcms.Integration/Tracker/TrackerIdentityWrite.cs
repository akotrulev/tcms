using Tcms.Http.Contract;
using View = Tcms.Http.Contract.TrackerIdentity;

namespace Tcms.Integration.Tracker;

/// <summary>What an identity call answered — the Java <c>TrackerIdentityService.Outcome</c>.</summary>
internal abstract record TrackerIdentityWrite
{
    private TrackerIdentityWrite()
    {
    }

    internal sealed record NotFound : TrackerIdentityWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : TrackerIdentityWrite;

    /// <summary>The same person wrote the same connection twice at once.</summary>
    internal sealed record Stale : TrackerIdentityWrite;

    internal sealed record Connected(View View, bool Created) : TrackerIdentityWrite;

    internal sealed record Disconnected : TrackerIdentityWrite;

    internal sealed record Checked(TrackerConnectionCheck Check) : TrackerIdentityWrite;
}
