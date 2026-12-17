namespace Tcms.Provisioning;

/// <summary>Why a table is not exported. The value is the manifest's, the Java enum's names.</summary>
internal static class ExportExclusion
{
    /// <summary>Reference data that is the same for every client on the instance.</summary>
    public const string InstanceReference = "INSTANCE_REFERENCE";

    /// <summary>Credential material and nothing else; every fact worth exporting is on a policed row.</summary>
    public const string CredentialOnly = "CREDENTIAL_ONLY";

    /// <summary>This instance's own plumbing.</summary>
    public const string InstanceInfrastructure = "INSTANCE_INFRASTRUCTURE";

    /// <summary>Real data that spans clients, so no honest single-company slice of it exists.</summary>
    public const string CrossCompany = "CROSS_COMPANY";
}
