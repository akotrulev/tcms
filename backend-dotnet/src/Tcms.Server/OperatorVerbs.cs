namespace Tcms.Server;

/// <summary>An operator command: the arguments after the verb, and the exit code it returns.</summary>
public delegate Task<int> OperatorVerb(IReadOnlyList<string> arguments, CancellationToken cancellationToken);

/// <summary>
/// The operator commands the image runs instead of the web host — <c>Tcms.Server migrate</c>, as the
/// Java image ran <c>provision-company</c> — dispatched on <c>args[0]</c> before the host is built.
/// </summary>
/// <remarks>
/// A first argument that starts with a lower-case letter and holds no <c>=</c> is a verb; anything else
/// (<c>--urls …</c>, <c>key=value</c>) is configuration for the web host, which then starts.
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
        if (args.Length == 0 || !IsVerb(args[0]))
        {
            return null;
        }

        if (verbs.TryGetValue(args[0], out var verb))
        {
            return await verb(args[1..], cancellationToken);
        }

        var known = verbs.Count == 0 ? "none" : string.Join(", ", verbs.Keys.Order(StringComparer.Ordinal));
        await error.WriteLineAsync($"Unknown verb '{args[0]}'. Known verbs: {known}.");
        return UnknownVerbExitCode;
    }

    private static bool IsVerb(string argument) =>
        argument.Length > 0 && char.IsAsciiLetterLower(argument[0]) && !argument.Contains('=', StringComparison.Ordinal);
}
