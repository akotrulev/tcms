namespace Tcms.Identity;

/// <summary><c>PUT /company/modules</c>'s body: nullable flags, so a missing one is a field error and never "off".</summary>
public sealed record CompanyModulesBody(bool? Time, bool? Staffing, bool? Clients, bool? Billing);
