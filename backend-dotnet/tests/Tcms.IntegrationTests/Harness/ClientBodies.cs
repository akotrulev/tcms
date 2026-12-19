using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The client and contact bodies the Java CRM tests wrote (plan 032 Q1).</summary>
public static class ClientBodies
{
    /// <summary>A client that says its name and nothing else.</summary>
    public static ClientInput Named(string name) => new(null, null, null, name, null, null);

    public static ClientInput Archived(string name) => new(null, null, null, name, null, ClientInputStatus.ARCHIVED);

    /// <summary>A client with a location and an industry.</summary>
    public static ClientInput Located(string name, string location, string industry) => new(null, industry, location, name, null, null);

    public static ClientContactInput Contact(string name, string? role = null, string? email = null, string? phone = null) =>
        new(email, name, phone, role);
}
