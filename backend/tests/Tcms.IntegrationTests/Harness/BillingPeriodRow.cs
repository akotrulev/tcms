namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>timesheet_period</c> row as <c>BillingTestBase.period</c> wrote it (plan 032 Q2).</summary>
public sealed record BillingPeriodRow(Guid PersonId, DateOnly StartsOn, DateOnly EndsOn, string State)
{
    public DateTimeOffset? DecidedAt { get; init; }

    public Guid? DecidedBy { get; init; }
}
