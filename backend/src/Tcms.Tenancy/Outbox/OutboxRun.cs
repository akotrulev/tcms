namespace Tcms.Tenancy;

/// <summary>What one <see cref="OutboxDispatcherService.RunOnceAsync"/> pass did.</summary>
public sealed record OutboxRun(int Companies, int FailedCompanies, int Delivered);
