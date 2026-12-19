using Tcms.Identity.Persistence;

namespace Tcms.Server.Seeding;

/// <summary>A built-in role's id by the name the plan uses for it.</summary>
public static class DemoRoles
{
    public const string TestLead = "Test Lead";
    public const string TestEngineer = "Test Engineer";
    public const string Viewer = "Viewer";
    public const string AutomationService = "Automation Service";
    public const string Agent = "Agent";

    public static Guid? IdByName(string name) => name switch
    {
        TestLead => Role.TestLeadId,
        TestEngineer => Role.TestEngineerId,
        Viewer => Role.ViewerId,
        AutomationService => Role.AutomationServiceId,
        Agent => Role.AgentId,
        _ => null,
    };
}
