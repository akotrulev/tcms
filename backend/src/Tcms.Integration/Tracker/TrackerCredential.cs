using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>One person's opened credential, held for one call. Its text never carries the secret or the account.</summary>
internal sealed record TrackerCredential(TrackerProvider Provider, string BaseUrl, string? AccountId, string Secret)
{
    public override string ToString() => $"TrackerCredential[provider={Provider}, baseUrl={BaseUrl}, secret=***]";
}
