namespace Tcms.Tenancy.UnitTests;

/// <summary>A company-owned entity in this test assembly's module, so the filter convention has something to apply to.</summary>
internal sealed class ProbeRow : ICompanyOwned
{
    private ProbeRow()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }
}
