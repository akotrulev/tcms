namespace Tcms.Server.Seeding;

/// <summary>What <c>seed-demo-data</c> creates, as data rather than as code (the Java <c>DemoSeedPlan</c>).</summary>
/// <remarks>Two companies: one rich enough to fill every screen, and one that exists so isolation is visible from the UI.</remarks>
public static class DemoSeedPlan
{
    /// <summary>The one password every seeded person gets; longer than the password policy asks.</summary>
    public const string Password = "tcms-demo-2026";

    /// <summary>The rich company: four projects at three depths, one of them archived.</summary>
    public static readonly CompanySpec Northwind = new(
        "northwind",
        "Northwind Retail",
        "admin@northwind.test",
        "Dana Whitfield",
        [
            new("lead@northwind.test", "Priya Raman", DemoRoles.Manager, ["WEB", "MOB", "PAY", "LEG"]),
            new("engineer@northwind.test", "Marco Ferreira", DemoRoles.Member, ["WEB", "MOB"]),
            Person.CompanyWide("tester@northwind.test", "Aiko Tanaka", DemoRoles.Member),
        ],
        [
            new("WEB", "Storefront Web", "The customer-facing shop — catalogue, cart, checkout and account.", Depth.Full, false),
            new("MOB", "Mobile Apps", "iOS and Android shopping apps, sharing the storefront's API.", Depth.Partial, false),
            new("PAY", "Payments Platform", "Card capture, settlement and refunds. Newly opened — no tests yet.", Depth.Empty, false),
            new("LEG", "Legacy Portal", "Retired in 2025. Kept for its history.", Depth.Empty, true),
        ]);

    /// <summary>The second company, small on purpose: somewhere the Northwind people cannot see.</summary>
    public static readonly CompanySpec Vertex = new(
        "vertex",
        "Vertex Health",
        "admin@vertex.test",
        "Ines Duarte",
        [
            new("lead@vertex.test", "Samir Haddad", DemoRoles.Manager, ["EHR"]),
            new("member@vertex.test", "Noor Aziz", DemoRoles.Member, ["EHR"]),
        ],
        [new("EHR", "Patient Records", "Clinical record keeping — the regulated half of the product.", Depth.Partial, false)]);

    public static readonly IReadOnlyList<CompanySpec> Companies = [Northwind, Vertex];

    /// <summary>How much content a project receives.</summary>
    public enum Depth
    {
        /// <summary>Every screen populated: suites, cases, plans, runs, results, docs, reports, board.</summary>
        Full,

        /// <summary>The repository and one run.</summary>
        Partial,

        /// <summary>Nothing but the seeded defaults, so the empty states are reachable.</summary>
        Empty,
    }

    /// <summary>A person to create in a company, and the role they hold.</summary>
    /// <param name="RoleName">A built-in role. A name is used here and nowhere else: this is a fixture choosing which grant to
    /// make, not code deciding what somebody may do.</param>
    /// <param name="ProjectKeys">The projects the grant applies to, or empty for a company-wide grant.</param>
    public sealed record Person(string Email, string DisplayName, string RoleName, IReadOnlyList<string> ProjectKeys)
    {
        public static Person CompanyWide(string email, string displayName, string roleName) => new(email, displayName, roleName, []);
    }

    public sealed record ProjectSpec(string Key, string Name, string Description, Depth Depth, bool Archived);

    public sealed record CompanySpec(
        string Slug,
        string DisplayName,
        string AdminEmail,
        string AdminName,
        IReadOnlyList<Person> People,
        IReadOnlyList<ProjectSpec> Projects);
}
