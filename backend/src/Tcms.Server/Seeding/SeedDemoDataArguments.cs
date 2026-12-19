namespace Tcms.Server.Seeding;

/// <summary><c>seed-demo-data</c>'s one flag, and the options it refuses.</summary>
/// <param name="Force">Add content to a project that already holds some.</param>
/// <param name="Unrecognised">The names of the options that are neither the flag nor configuration, without dashes.</param>
public sealed record SeedDemoDataArguments(bool Force, IReadOnlyList<string> Unrecognised)
{
    private const string Prefix = "--";
    private const string ForceFlag = "force";

    /// <summary>
    /// Whether <paramref name="argument"/> is an option of the verb, known or not, rather than configuration: a
    /// <c>--Section:Key=value</c> or <c>--environment</c>. Own options are kept from the configuration's command line, which
    /// would read the argument after a bare flag as its value and lose that setting.
    /// </summary>
    public static bool IsOwn(string argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        if (!argument.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var name = NameOf(argument);
        return !name.Contains(':', StringComparison.Ordinal) && name != "environment";
    }

    public static SeedDemoDataArguments Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var own = arguments.Where(IsOwn).Select(NameOf).Distinct(StringComparer.Ordinal).ToList();
        return new SeedDemoDataArguments(
            own.Contains(ForceFlag, StringComparer.Ordinal), [.. own.Where(name => name != ForceFlag)]);
    }

    private static string NameOf(string argument) => argument[Prefix.Length..].Split('=', 2)[0];
}
