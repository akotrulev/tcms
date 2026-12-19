namespace Tcms.Provisioning;

/// <summary>What a command tells its operator: the exit code and the lines it prints on stdout.</summary>
internal sealed record OperatorAnswer(int ExitCode, IReadOnlyList<string> Lines);
