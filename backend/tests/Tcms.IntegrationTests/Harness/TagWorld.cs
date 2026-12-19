namespace Tcms.IntegrationTests.Harness;

/// <summary>The ids of the world <see cref="TagSeeder"/> wrote: Acme's banking, mobile and untagged projects, Umbra's, and the three people.</summary>
public sealed record TagWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid Empty,
    Guid UmbraBanking,
    Guid Engineer,
    Guid NoGrant,
    Guid Outsider);
