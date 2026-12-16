using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Tcms.Http.Telemetry;

/// <summary>
/// The only place an <see cref="ActivitySource"/> or a <see cref="Meter"/> is created (plan 026 §4; an architecture
/// test holds it). Each module asks once, keeps the result in a <c>static readonly</c> field and reuses it, and
/// <c>AddTcmsTelemetry()</c> subscribes to <see cref="Wildcard"/>, so a module adds instruments without touching the host.
/// </summary>
/// <remarks>
/// Static rather than <c>IMeterFactory</c> (the be-dotnet default), because plan 026 §4 names one source and one meter
/// per module for the life of the process, shared by singletons and scoped services alike. The cache is the
/// synchronised kind: a <see cref="Lazy{T}"/> per name, so two first callers never create two sources.
/// </remarks>
public static class TcmsTelemetry
{
    /// <summary>The prefix of every source and meter name.</summary>
    public const string Prefix = "Tcms";

    /// <summary>What the tracer and meter providers subscribe to.</summary>
    public const string Wildcard = Prefix + ".*";

    private static readonly ConcurrentDictionary<string, Lazy<ModuleTelemetry>> Modules = new(StringComparer.Ordinal);

    /// <summary>
    /// <paramref name="module"/>'s source and meter, named <c>Tcms.&lt;Module&gt;</c>; the same pair on every call.
    /// </summary>
    /// <param name="module">The project name after <c>Tcms.</c>: <c>Tenancy</c>, <c>Auth</c>. PascalCase, no dot.</param>
    /// <exception cref="ArgumentException"><paramref name="module"/> is not a PascalCase name.</exception>
    public static ModuleTelemetry For(string module)
    {
        if (!IsModuleName(module))
        {
            throw new ArgumentException(
                $"A module is named as its project after '{Prefix}.' — PascalCase letters and digits, no dot — not '{module}'.",
                nameof(module));
        }

        return Modules.GetOrAdd(module, static name => new Lazy<ModuleTelemetry>(() => Create($"{Prefix}.{name}"))).Value;
    }

    private static bool IsModuleName(string? module) =>
        !string.IsNullOrEmpty(module) && char.IsAsciiLetterUpper(module[0]) && module.All(char.IsAsciiLetterOrDigit);

    private static ModuleTelemetry Create(string name) => new(new ActivitySource(name), new Meter(name));
}
