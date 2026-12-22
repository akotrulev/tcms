using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>Stack <c>Backend</c> with its open release <c>2.4.0</c>, one task of it in area Checkout and one in Payments.</summary>
public sealed record AreaShop(StackIds Backend, string CheckoutCard, string PaymentsCard);

/// <summary>
/// The same release holding twelve tasks in Checkout, numbers ascending, which the default limit of 9 splits <c>9·3</c>; a story in
/// Payments with <paramref name="Subtask"/> under it; and a task that only targets the release, so a cut moves it on.
/// </summary>
public sealed record AreaPartsShop(StackIds Backend, IReadOnlyList<string> Checkout, string Subtask, string Targeting);
