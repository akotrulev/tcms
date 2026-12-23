using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// The test cases' <c>PAY</c> (TD2, Setup), fresh for every test in a company of its own: stacks <c>Backend</c> and <c>Frontend</c>
/// (<c>Mobile</c> archived), the epic <c>PAY-1</c>, its story <c>PAY-2</c> with the sub-task <c>PAY-3</c>, and the story <c>PAY-4</c>, so
/// the next issue is <c>PAY-5</c>. <c>Zed</c> is in the company and no project, <c>Pia</c> manages the other project <c>OPS</c>,
/// <c>Uma</c> manages a project of another company.
/// </summary>
public sealed record AcceptWorld(
    Guid Company,
    Guid Project,
    Guid Backend,
    Guid BackendRelease,
    Guid Frontend,
    Guid FrontendRelease,
    StackActor Mara,
    StackActor Milo,
    StackActor MiloAssistant,
    StackActor Ci,
    StackActor Zed,
    StackActor Pia,
    StackActor PiaAssistant,
    StackActor Uma);
