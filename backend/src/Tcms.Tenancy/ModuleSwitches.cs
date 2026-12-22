namespace Tcms.Tenancy;

/// <summary>Which of the four modules a company has on. <see cref="AllOff"/> is also the answer with no company open.</summary>
public sealed record ModuleSwitches(bool Time, bool Staffing, bool Clients, bool Billing)
{
    public static ModuleSwitches AllOff { get; } = new(Time: false, Staffing: false, Clients: false, Billing: false);

    public static ModuleSwitches AllOn { get; } = new(Time: true, Staffing: true, Clients: true, Billing: true);

    public bool IsOn(CompanyModule module) => module switch
    {
        CompanyModule.Time => Time,
        CompanyModule.Staffing => Staffing,
        CompanyModule.Clients => Clients,
        CompanyModule.Billing => Billing,
        _ => throw new ArgumentOutOfRangeException(nameof(module), module, "Not a company module."),
    };
}
