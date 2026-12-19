namespace Tcms.Server;

/// <summary>An operator command: the arguments after the verb, and the exit code it returns.</summary>
public delegate Task<int> OperatorVerb(IReadOnlyList<string> arguments, CancellationToken cancellationToken);

/// <summary>
/// The operator commands the image runs instead of the web host — <c>Tcms.Server migrate</c>, as the
/// Java image ran <c>provision-company</c> — dispatched before the host is built.
/// </summary>
/// <remarks>
/// A registered verb is found wherever it stands among the arguments, by its exact name: one that configuration
/// precedes would otherwise start a server that never exits. With none, a first argument that starts with a
/// lower-case letter and holds no <c>=</c> is an unknown verb; anything else (<c>--urls …</c>, <c>key=value</c>)
/// is configuration for the web host, which then starts.
/// </remarks>
public sealed class OperatorVerbs(IReadOnlyDictionary<string, OperatorVerb> verbs)
{
    public const int UnknownVerbExitCode = 2;

    /// <returns>The verb's exit code, or null when <paramref name="args"/> name no verb and the web host
    /// should start.</returns>
    public async Task<int?> DispatchAsync(string[] args, TextWriter error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(error);
        var position = Array.FindIndex(args, verbs.ContainsKey);
        if (position >= 0)
        {
            return await verbs[args[position]]([.. args[..position], .. args[(position + 1)..]], cancellationToken);
        }

        if (args.Length == 0 || !IsVerb(args[0]))
        {
            return null;
        }

        var known = verbs.Count == 0 ? "none" : string.Join(", ", verbs.Keys.Order(StringComparer.Ordinal));
        await error.WriteLineAsync($"Unknown verb '{args[0]}'. Known verbs: {known}.");
        return UnknownVerbExitCode;
    }

    private static bool IsVerb(string argument) =>
        argument.Length > 0 && char.IsAsciiLetterLower(argument[0]) && !argument.Contains('=', StringComparison.Ordinal);
}
