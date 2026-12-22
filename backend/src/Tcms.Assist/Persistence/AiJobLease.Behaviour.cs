namespace Tcms.Assist.Persistence;

public sealed partial class AiJobLease
{
    internal static AiJobLease Open(Guid leaseId, Guid companyId, Guid jobId) =>
        new() { LeaseId = leaseId, CompanyId = companyId, JobId = jobId };
}
