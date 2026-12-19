using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Runs an operator verb and returns its exit code, stdout and stderr as a <see cref="VerbRun"/>. It runs in process,
/// the way the image runs <c>Tcms.Server &lt;verb&gt; …</c> (plan 026 Q7): the server assembly's own entry point is
/// invoked with the verb and its arguments. An unknown verb answers exit 2 with <c>Unknown verb</c> on stderr, so a verb
/// test asserts the message beside an exit code of 2.
/// </summary>
/// <remarks>
/// <para>Configuration travels as <c>--Key=Value</c> arguments after the verb's own, which is how <c>MigrateVerb</c>
/// reads it (<c>Host.CreateApplicationBuilder</c>'s command-line source; verbs run before any host is built). The
/// runner passes the owner connection — the verbs connect as <c>tcms_owner</c> (plan 026 §5) — the invitation base
/// URL the run's host uses, and three blob roots in a directory of its own. Plan 026's verbs get no
/// <c>ConnectionStrings:App</c> and no session signing key: one that needed the web host's settings would be one that
/// starts the web host. The two root verbs write through module services as <c>tcms_app</c> (plan 033 D14), so they
/// also get what the compose service gives its verbs: the app connection and the three secrets.</para>
/// <para>A run that has not returned within <see cref="Deadline"/> fails with <see cref="TimeoutException"/>: the
/// Java's own failure here was a CLI that did its work and then served forever.</para>
/// </remarks>
public sealed class OperatorVerbRunner : IDisposable
{
    public static readonly TimeSpan Deadline = TimeSpan.FromMinutes(2);

    private readonly PostgresFixture postgres;
    private readonly DirectoryInfo workspace;

    /// <param name="postgres">The run's database (<see cref="IntegrationSuite.Postgres"/>).</param>
    public OperatorVerbRunner(PostgresFixture postgres)
    {
        this.postgres = postgres;
        workspace = Directory.CreateTempSubdirectory("tcms-verbs-");
        EvidenceRoot = workspace.CreateSubdirectory("evidence").FullName;
        ReportsRoot = workspace.CreateSubdirectory("reports").FullName;
        RawReportsRoot = workspace.CreateSubdirectory("raw-reports").FullName;
        OutputDirectory = workspace.CreateSubdirectory("out").FullName;
    }

    /// <summary><c>Storage:Evidence:Root</c> as the verbs see it; a test writes a blob's bytes under it.</summary>
    public string EvidenceRoot { get; }

    public string ReportsRoot { get; }

    public string RawReportsRoot { get; }

    /// <summary>Where a test points <c>export-company --out</c>.</summary>
    public string OutputDirectory { get; }

    public async Task<VerbRun> RunAsync(string verb, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        string[] args = [verb, .. arguments, .. Settings(postgres), .. ModuleSettings(postgres, verb)];
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var exitCode = await RunCapturedAsync(args, stdout, stderr).WaitAsync(Deadline, cancellationToken);
        return new VerbRun(verb, exitCode, stdout.ToString(), stderr.ToString());
    }

    public void Dispose() => workspace.Delete(recursive: true);

    private IEnumerable<string> Settings(PostgresFixture database) =>
    [
        $"--ConnectionStrings:Owner={database.OwnerConnectionString}",
        $"--Tcms:Invitation:BaseUrl={TcmsAppFactory.InvitationBaseUrl}",
        $"--Storage:Evidence:Root={EvidenceRoot}",
        $"--Storage:Reports:Root={ReportsRoot}",
        $"--Storage:RawReports:Root={RawReportsRoot}",
    ];

    private static IEnumerable<string> ModuleSettings(PostgresFixture database, string verb) =>
        verb is OperatorVerbFlow.SeedDemoData or OperatorVerbFlow.MigrateGherkinSource
            ?
            [
                $"--ConnectionStrings:App={database.AppConnectionStringPooled}",
                $"--Tcms:Auth:Jwt:Secret={RandomKey(48)}",
                $"--Tcms:Auth:ProviderSecretKey={RandomKey(32)}",
                $"--Tcms:Integration:SecretKey={RandomKey(32)}",
            ]
            : [];

    private static string RandomKey(int bytes) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));

    /// <summary>The capture is set in this method's own flow, so it ends with it and never reaches the caller's.</summary>
    private static async Task<int> RunCapturedAsync(string[] args, TextWriter stdout, TextWriter stderr)
    {
        FlowConsole.Install();
        FlowConsole.CaptureInThisFlow(stdout, stderr);
        var result = await Task.Run(() => InvokeEntryPoint(args));
        return result switch
        {
            int exitCode => exitCode,
            Task<int> running => await running,
            _ => throw new InvalidOperationException(
                $"Tcms.Server's entry point returned {result?.GetType().Name ?? "nothing"}, not an exit code."),
        };
    }

    private static object? InvokeEntryPoint(string[] args)
    {
        var entryPoint = typeof(Program).Assembly.EntryPoint
            ?? throw new InvalidOperationException("Tcms.Server has no entry point.");
        try
        {
            return entryPoint.Invoke(null, [args]);
        }
        catch (TargetInvocationException invocation) when (invocation.InnerException is { } thrown)
        {
            ExceptionDispatchInfo.Throw(thrown);
            throw;
        }
    }
}
