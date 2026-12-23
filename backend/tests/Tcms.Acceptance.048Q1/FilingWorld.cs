using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// TD2's setup: Acme with project <c>PAY</c> (<c>Checkout</c>; stacks <c>Backend</c> and <c>Frontend</c> active, <c>Mobile</c> archived) holding
/// <c>PAY-1</c> to <c>PAY-4</c>, a second project <c>OPS</c>, and Umbra, another company. <c>Mara</c> manages and <c>Milo</c> is a member of
/// <c>PAY</c>; <c>Zed</c> holds no grant; <c>Pia</c> manages <c>OPS</c>; <c>Uma</c> manages Umbra's project.
/// </summary>
public sealed record FilingWorld(
    Guid Company,
    Guid Project,
    Guid OtherProject,
    Guid Backend,
    Guid Frontend,
    StackActor Mara,
    StackActor Milo,
    StackActor MiloAssistant,
    Guid MiloAssistantTokenId,
    StackActor Ci,
    StackActor Zed,
    StackActor Pia,
    StackActor PiaAssistant,
    StackActor Uma);
