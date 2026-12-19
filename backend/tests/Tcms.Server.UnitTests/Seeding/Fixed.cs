using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>A clock that stands still, and the cast the seeder tests author as.</summary>
internal sealed class Fixed(DateTimeOffset now) : TimeProvider
{
    public static readonly Fixed MidDecember = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));

    public static readonly DemoCast Cast = new(
        Ids.Of("company"),
        Ids.Of("admin"),
        new Dictionary<string, Guid>
        {
            ["lead@x"] = Ids.Of("lead"),
            ["engineer@x"] = Ids.Of("engineer"),
            ["tester@x"] = Ids.Of("tester"),
        });

    public static readonly Guid Project = Ids.Of("WEB");

    public override DateTimeOffset GetUtcNow() => now;
}
