namespace Tcms.IntegrationTests.Harness;

/// <summary>One <see cref="CompositionBoardSeeder"/> seed: <c>ACME</c> and <c>BERG</c>, Dana on both, Mira on the first.</summary>
public sealed record CompositionBoardWorld(Guid CompanyId, Guid Storefront, Guid Portal, Guid Dana, Guid Mira);
