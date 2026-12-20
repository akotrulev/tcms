namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// Acme with two projects, <c>STK</c> and <c>STO</c>, each seeded with its "Main" stack and open release <c>1.0.0</c>, and Umbra, another
/// company whose project is keyed <c>STK</c> too. <c>Manager</c> and <c>Member</c> hold their role on <c>STK</c> only; <c>ManagerAssistant</c> and
/// <c>MemberAssistant</c> are the assistants their owners connected; <c>Ci</c> is an Automation Service credential on <c>STK</c>;
/// <c>NoGrant</c> belongs to Acme and no project; <c>Outsider</c> manages Umbra's project. The <c>Main*</c> ids are read back from the
/// database, so arranging them depends on no operation under test.
/// </summary>
public sealed record StacksWorld(
    Guid Company,
    Guid Project,
    Guid OtherProject,
    Guid UmbraCompany,
    Guid UmbraProject,
    Guid Main,
    Guid MainRelease,
    Guid OtherMain,
    Guid OtherMainRelease,
    Guid UmbraMain,
    Guid UmbraMainRelease,
    StackActor Manager,
    StackActor Member,
    StackActor ManagerAssistant,
    StackActor MemberAssistant,
    StackActor Ci,
    StackActor NoGrant,
    StackActor Outsider);
