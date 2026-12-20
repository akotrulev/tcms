namespace Tcms.Identity.Persistence;

public sealed partial class CompanyEmailDomain
{
    public static CompanyEmailDomain Claim(Guid id, Guid companyId, string domain, DateTimeOffset now) =>
        new() { Id = id, CompanyId = companyId, Domain = domain, CreatedAt = now.UtcDateTime };
}
