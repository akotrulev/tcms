using System.Text;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// <c>Console.Out</c> / <c>Console.Error</c> routed per async flow: a flow that called <see cref="CaptureInThisFlow"/>
/// writes into its own writers, every other flow (NUnit's, a host's logger) into the writer that was there before. The
/// operator verbs write to the process console, as the Java's <c>System.out</c> did, so this is how
/// <see cref="OperatorVerbRunner"/> reads one run's output without taking anyone else's.
/// </summary>
/// <remarks>
/// The console is process-global, so the installed pair is too. <see cref="Install"/> re-wraps whatever is current
/// when somebody else (NUnit) replaced the console since the last install.
/// </remarks>
internal sealed class FlowConsole : TextWriter
{
    private static readonly AsyncLocal<CapturedStreams?> Captured = new();
    private static readonly Lock Gate = new();
    private static TextWriter? installedOut;
    private static TextWriter? installedError;

    private readonly TextWriter fallback;
    private readonly bool isError;

    private FlowConsole(TextWriter fallback, bool isError)
    {
        this.fallback = fallback;
        this.isError = isError;
    }

    public override Encoding Encoding => fallback.Encoding;

    private TextWriter Target => Captured.Value switch
    {
        { } streams when isError => streams.Error,
        { } streams => streams.Out,
        _ => fallback,
    };

    public static void Install()
    {
        lock (Gate)
        {
            if (!ReferenceEquals(Console.Out, installedOut))
            {
                Console.SetOut(new FlowConsole(Console.Out, isError: false));
                installedOut = Console.Out;
            }

            if (!ReferenceEquals(Console.Error, installedError))
            {
                Console.SetError(new FlowConsole(Console.Error, isError: true));
                installedError = Console.Error;
            }
        }
    }

    /// <summary>From here on, this flow and the flows it starts write into <paramref name="stdout"/> and <paramref name="stderr"/>.</summary>
    public static void CaptureInThisFlow(TextWriter stdout, TextWriter stderr) =>
        Captured.Value = new CapturedStreams(TextWriter.Synchronized(stdout), TextWriter.Synchronized(stderr));

    public override void Write(char value) => Target.Write(value);

    public override void Write(char[] buffer, int index, int count) => Target.Write(buffer, index, count);

    public override void Write(string? value) => Target.Write(value);

    public override void WriteLine(string? value) => Target.WriteLine(value);

    public override Task WriteAsync(string? value) => Target.WriteAsync(value);

    public override Task WriteLineAsync(string? value) => Target.WriteLineAsync(value);

    public override void Flush() => Target.Flush();

    public override Task FlushAsync() => Target.FlushAsync();

    private sealed record CapturedStreams(TextWriter Out, TextWriter Error);
}
