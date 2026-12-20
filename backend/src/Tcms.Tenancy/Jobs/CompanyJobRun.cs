namespace Tcms.Tenancy.Jobs;

/// <summary>What one <see cref="CompanyJobScope.ForEachCompanyAsync"/> pass did: companies visited, and how many of them failed.</summary>
public sealed record CompanyJobRun(int Companies, int Failed);
