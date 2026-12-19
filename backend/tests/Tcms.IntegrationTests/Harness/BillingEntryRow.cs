namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>time_entry</c> on a fortnight, for <c>billing</c>'s fixtures (plan 032 Q2).</summary>
public sealed record BillingEntryRow(Guid PeriodId, Guid PersonId, DateOnly SpentOn, decimal Hours);
