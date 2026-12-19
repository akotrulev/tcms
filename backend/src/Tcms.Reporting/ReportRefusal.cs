namespace Tcms.Reporting;

/// <summary>
/// An <see cref="ArgumentException"/> whose message was written for the person who asked for the report. The job runner stores
/// only these as a job's error: a library's <see cref="ArgumentException"/> has the same type and a message naming internals.
/// </summary>
internal static class ReportRefusal
{
    private const string Marker = "tcms.reporting.refusal";

    public static ArgumentException Because(string sentence, Exception? cause = null)
    {
        var refusal = new ArgumentException(sentence, cause);
        refusal.Data[Marker] = true;
        return refusal;
    }

    public static bool IsRefusal(ArgumentException failure) => failure.Data.Contains(Marker);
}
