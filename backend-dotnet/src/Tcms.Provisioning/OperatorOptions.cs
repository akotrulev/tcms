namespace Tcms.Provisioning;

/// <summary>
/// A verb's <c>--name=value</c> arguments, read as Spring's <c>ApplicationArguments</c> read them for the Java commands:
/// exact, case-sensitive names, and a blank value counts as absent. Arguments nobody asks for (the host's own
/// <c>--ConnectionStrings:Owner=…</c>) are ignored.
/// </summary>
internal sealed class OperatorOptions(IReadOnlyList<string> arguments)
{
    /// <exception cref="OperatorUsageException">The option is absent, blank or given more than once.</exception>
    public string Required(string option) =>
        Optional(option) ?? throw new OperatorUsageException($"Missing required argument --{option}");

    /// <exception cref="OperatorUsageException">The option is given more than once: picking one would act on a company the
    /// operator may not have meant.</exception>
    public string? Optional(string option)
    {
        var prefix = $"--{option}=";
        var values = arguments
            .Where(argument => argument.StartsWith(prefix, StringComparison.Ordinal))
            .Select(argument => argument[prefix.Length..])
            .ToList();
        return values switch
        {
            [] => null,
            [var only] => string.IsNullOrWhiteSpace(only) ? null : only,
            _ => throw new OperatorUsageException($"--{option} was given more than once"),
        };
    }
}
