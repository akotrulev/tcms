using System.Net;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What a test double needs to know about the backend under test, the in-process .NET host (plan 033 D5).
/// </summary>
public sealed class Target
{
    /// <summary>The name the backend reaches a test double on this machine by (plan 026 Q2): it shares the loopback.</summary>
    public string HostSeenByTheBackend { get; } = IPAddress.Loopback.ToString();

    /// <summary>Where an in-process double listens so <see cref="HostSeenByTheBackend"/> reaches it.</summary>
    public IPAddress DoubleListenAddress { get; } = IPAddress.Loopback;
}
