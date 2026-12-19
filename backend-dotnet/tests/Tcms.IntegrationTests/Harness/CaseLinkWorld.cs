namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// <see cref="DocPageWorld"/> and the cases a link hangs from: <see cref="Case"/> (<c>DCOLB-1</c>) and <see cref="OtherCase"/> in Banking,
/// <see cref="SiblingCase"/> in the sibling project Locked, and <see cref="DeletedCase"/>, a soft-deleted case of Banking.
/// </summary>
public sealed record CaseLinkWorld(DocPageWorld Tenants, Guid Case, Guid OtherCase, Guid SiblingCase, Guid DeletedCase);
