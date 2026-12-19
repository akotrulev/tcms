namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// <see cref="DocPageWorld"/> and the plans the artifact register is asked about: <see cref="Plan"/> and <see cref="SecondPlan"/> in Banking,
/// <see cref="ForeignPlan"/> in the sibling project Locked.
/// </summary>
public sealed record ArtifactWorld(DocPageWorld Tenants, Guid Plan, Guid SecondPlan, Guid ForeignPlan);
