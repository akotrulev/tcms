namespace Tcms.Tenancy.UnitTests;

/// <summary>An instance-level entity (no <c>company_id</c>), like <c>company</c>: no filter.</summary>
internal sealed class InstanceProbe
{
    private InstanceProbe()
    {
    }

    public Guid Id { get; private set; }
}
