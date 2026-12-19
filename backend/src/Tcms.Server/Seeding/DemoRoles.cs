using Tcms.Identity.Persistence;

namespace Tcms.Server.Seeding;

/// <summary>A built-in role's id by the name the plan uses for it.</summary>
public static class DemoRoles
{
    public const string Manager = "Manager";
    public const string Member = "Member";
    public const string AutomationService = "Automation Service";
    public const string Agent = "Agent";

    public static Guid? IdByName(string name) => name switch
    {
        Manager => Role.ManagerId,
        Member => Role.MemberId,
        AutomationService => Role.AutomationServiceId,
        Agent => Role.AgentId,
        _ => null,
    };
}
