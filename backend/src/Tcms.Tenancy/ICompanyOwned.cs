namespace Tcms.Tenancy;

/// <summary>
/// An entity on a table with a <c>company_id</c> column — every company-owned table (ERD §0.1).
/// <c>TcmsDbContext</c> gives each one the company query filter, the application layer under the RLS policy.
/// </summary>
/// <remarks>
/// Not for the instance-level tables on the ERD §0.1 exception list (<c>company</c>,
/// <c>instance_role_assignment</c> and the rest): they carry no <c>company_id</c> and no policy.
/// </remarks>
public interface ICompanyOwned
{
    Guid CompanyId { get; }
}
