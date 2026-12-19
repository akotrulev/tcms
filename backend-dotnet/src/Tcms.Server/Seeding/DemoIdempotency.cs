namespace Tcms.Server.Seeding;

/// <summary>
/// The seeders' <c>Idempotency-Key</c> (the Java <c>DemoProjectSeeder.idempotencyKey</c>): deterministic, so a service that takes
/// one answers a repeat with the row it already made.
/// </summary>
public static class DemoIdempotency
{
    public static string Key(Guid projectId, string kind, string name) => $"demo-seed:{projectId}:{kind}:{name}";
}
