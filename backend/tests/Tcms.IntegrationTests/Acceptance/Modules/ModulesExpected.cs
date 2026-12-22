using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// The literals of the spec's <c>## Error handling</c> and of the cases' <c>M-</c> sentences, and the switch sets the
/// tests send, named Time-Staffing-Clients-Billing as the cases write them (<c>1100</c> is Time and Staffing on).
/// </summary>
public static class ModulesExpected
{
    public const string Type = "module-off";
    public const string Title = "Switched off";
    public const string BillingRule = "Billing needs Time and Clients switched on.";
    public const string Time = "Time is switched off for this company. A company administrator can switch it on under Administration → Modules.";
    public const string Staffing = "Staffing is switched off for this company. A company administrator can switch it on under Administration → Modules.";
    public const string Clients = "Clients is switched off for this company. A company administrator can switch it on under Administration → Modules.";
    public const string Billing = "Billing is switched off for this company. A company administrator can switch it on under Administration → Modules.";

    /// <summary>The four switches in the cases' order; the contract's constructor takes them alphabetically.</summary>
    public static CompanyModules Switches(bool time, bool staffing, bool clients, bool billing) =>
        new(billing: billing, clients: clients, staffing: staffing, time: time);

    public static CompanyModules AllOn { get; } = Switches(time: true, staffing: true, clients: true, billing: true);

    public static CompanyModules AllOff { get; } = Switches(time: false, staffing: false, clients: false, billing: false);
}
