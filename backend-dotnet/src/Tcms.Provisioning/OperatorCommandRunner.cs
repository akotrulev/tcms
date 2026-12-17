using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Tcms.Http.Telemetry;

namespace Tcms.Provisioning;

/// <summary>
/// Runs one operator verb and prints its answer: what the four Java runners each did around their own work. Usage and
/// refusals go to <c>output</c>, so an operator need not look past a timestamp for them; a failure's cause goes to the log.
/// </summary>
public sealed partial class OperatorCommandRunner
{
    private readonly IReadOnlyList<IOperatorCommand> commands;
    private readonly ILogger<OperatorCommandRunner> logger;

    internal OperatorCommandRunner(IEnumerable<IOperatorCommand> commands, ILogger<OperatorCommandRunner> logger)
    {
        this.commands = [.. commands];
        this.logger = logger;
    }

    /// <param name="verb">One of <see cref="OperatorCommands.All"/>.</param>
    /// <returns>The process's exit code.</returns>
    public async Task<int> RunAsync(
        string verb, IReadOnlyList<string> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        var command = commands.Single(candidate => candidate.Name == verb);
        using var activity = ProvisioningTelemetry.Source.StartActivity(command.SpanName);
        var answer = await AnswerAsync(command, new OperatorOptions(arguments), activity, cancellationToken);
        activity?.SetTag(ProvisioningTelemetry.ExitCode, answer.ExitCode);
        foreach (var line in answer.Lines)
        {
            await output.WriteLineAsync(line);
        }

        return answer.ExitCode;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The verb's outermost boundary: any failure is logged with its cause and answered as exit 1, the code a deployment script reads. Cancellation is rethrown first.")]
    private async Task<OperatorAnswer> AnswerAsync(
        IOperatorCommand command, OperatorOptions options, Activity? activity, CancellationToken cancellationToken)
    {
        try
        {
            return await command.RunAsync(options, cancellationToken);
        }
        catch (OperatorUsageException usage)
        {
            return new OperatorAnswer(OperatorExitCodes.Usage, [usage.Message, "", command.Usage]);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            LogFailed(failure, command.Name);
            return new OperatorAnswer(
                OperatorExitCodes.Failed,
                [$"{command.Name} failed and nothing was changed. The cause is in the log; re-running after fixing it is safe."]);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Operator verb {Verb} failed; nothing was changed")]
    private partial void LogFailed(Exception failure, string verb);
}
