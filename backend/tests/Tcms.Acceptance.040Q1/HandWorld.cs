namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// Acme with Alpha and Beta: Mara manages both, Mila is a Member of Alpha, Zed holds no grant, Ada is Company Admin. Mila's assistant
/// token and a CI credential are on Alpha. Alpha has areas <c>Payments</c> and <c>Checkout</c>, a retired <c>Cart</c>, the three seeded
/// audiences and the stacks <c>Web</c> and <c>API</c>; Beta has one area, <c>Search</c>.
/// </summary>
public sealed record HandWorld(
    Guid Company,
    Guid Alpha,
    Guid Beta,
    Guid Mara,
    Guid Mila,
    string MaraSession,
    string MilaSession,
    string ZedSession,
    string AdaSession,
    string MilaAssistant,
    string CiToken,
    Guid AreaDimension,
    Guid AudienceDimension,
    Guid Payments,
    Guid Checkout,
    Guid RetiredArea,
    Guid BetaArea,
    Guid Internal,
    Guid CustomerFacing,
    Guid OperatorFacing,
    Guid Web,
    Guid ApiStack,
    Guid TaskType);
