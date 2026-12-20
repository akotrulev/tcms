namespace Tcms.Tracker.Imports;

/// <summary>How a run ended: the issues it wrote, or the sentence for the person watching when it wrote nothing.</summary>
internal sealed record ImportResult(int IssuesWritten, string? FailureReason)
{
    /// <summary>What every failure says about the project: the write is one transaction.</summary>
    public const string Unchanged = "Nothing was written — the project is unchanged.";

    /// <summary>A failure with no sentence of its own.</summary>
    public const string Unexplained =
        "The import could not be completed. Nothing was written — the project is unchanged. The server log has the details.";

    public static ImportResult Written(int issues) => new(issues, null);

    public static ImportResult Failed(string reason) => new(0, reason);
}
