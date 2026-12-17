namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One operator verb run through <see cref="OperatorVerbRunner"/>: the verb, its exit code and what it wrote to stdout
/// and stderr. <see cref="ToString"/> is the evidence a failed assertion carries.
/// </summary>
public sealed record VerbRun(string Verb, int ExitCode, string Stdout, string Stderr)
{
    /// <summary>Both streams, for a message the Java wrote through its logger (console, either stream).</summary>
    public string Output => Stdout + Stderr;

    public override string ToString() =>
        $"{Verb} exited {ExitCode}{Environment.NewLine}--- stdout ---{Environment.NewLine}{Stdout}"
        + $"--- stderr ---{Environment.NewLine}{Stderr}";
}
