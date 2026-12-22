namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>A seeded person or credential: who it is and the bearer it sends.</summary>
public sealed record ApplyActor(Guid Id, string Token);

/// <summary>
/// Acme with projects Alpha (<c>ALP</c>) and Beta (<c>BET</c>), and Umbra, another company. Mara manages Alpha and Beta, Mila is a
/// Member of both, Nina belongs to Acme and no project. Alpha has the areas <c>Payments</c> and <c>Checkout</c>, the three seeded
/// audiences and the stacks <c>Main</c> (seeded), <c>Web</c> and <c>API</c>; Beta has the area <c>Mobile</c>.
/// </summary>
public sealed record ApplyWorld(
    Guid Company,
    Guid Alpha,
    Guid Beta,
    Guid Umbra,
    Guid UmbraProject,
    ApplyActor Mara,
    ApplyActor Mila,
    ApplyActor Nina,
    Guid Payments,
    Guid Checkout,
    Guid Internal,
    Guid CustomerFacing,
    Guid OperatorFacing,
    Guid Web,
    Guid Api);
