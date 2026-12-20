namespace Tcms.IntegrationTests.Harness;

/// <summary>One row of the tracker's <c>issue_fact</c> projection, with the columns <c>time</c> reads (plan 032 Q1).</summary>
public sealed record TimeIssueRow(string Key, string Title)
{
    public string TypeLevel { get; init; } = "STORY";

    public Guid? EpicId { get; init; }

    public decimal? EstimateHours { get; init; }
}
