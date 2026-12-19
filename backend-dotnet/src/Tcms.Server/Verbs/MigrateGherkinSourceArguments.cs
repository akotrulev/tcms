using Tcms.Provisioning;

namespace Tcms.Server.Verbs;

/// <summary><c>migrate-gherkin-source</c>'s two required arguments and its one flag (the Java <c>Arguments</c>).</summary>
public sealed record MigrateGherkinSourceArguments(string Slug, string Actor, bool DryRun)
{
    private const string SlugOption = "slug";
    private const string ActorOption = "actor";
    private const string DryRunFlag = "--dry-run";

    /// <summary>
    /// Whether <paramref name="argument"/> is the verb's own. These are kept from the configuration's command line, which
    /// would read the argument after a bare <c>--dry-run</c> as its value and lose that setting.
    /// </summary>
    public static bool IsOwn(string argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        var name = argument.Split('=', 2)[0];
        return name is $"--{SlugOption}" or $"--{ActorOption}" or DryRunFlag;
    }

    /// <exception cref="OperatorUsageException">An argument is missing, blank or repeated, or <c>--dry-run</c> was given a
    /// value: <c>--dry-run=false</c> reads as "do not rehearse", so ignoring the value would do the opposite.</exception>
    public static MigrateGherkinSourceArguments Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Any(argument => argument.StartsWith($"{DryRunFlag}=", StringComparison.Ordinal)))
        {
            throw new OperatorUsageException($"{DryRunFlag} takes no value");
        }

        var options = new OperatorOptions(arguments);
        return new MigrateGherkinSourceArguments(
            options.Required(SlugOption), options.Required(ActorOption), arguments.Contains(DryRunFlag, StringComparer.Ordinal));
    }
}
