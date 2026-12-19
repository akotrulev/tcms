namespace Tcms.IntegrationTests.Harness;

/// <summary>The ids of the world <see cref="CaseSearchSeeder"/> wrote: the granted, ungranted and shadow Acme projects, Umbra's one, and the four people.</summary>
public sealed record CaseSearchWorld(
    Guid Acme,
    Guid Umbra,
    Guid Granted,
    Guid Ungranted,
    Guid Shadow,
    Guid UmbraOne,
    Guid Seeker,
    Guid NoGrant,
    Guid Admin,
    Guid Outsider);
