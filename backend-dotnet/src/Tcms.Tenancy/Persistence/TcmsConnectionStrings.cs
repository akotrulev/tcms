namespace Tcms.Tenancy.Persistence;

/// <summary>
/// <c>ConnectionStrings:App</c> (the <c>tcms_app</c> pool — no ownership, no <c>BYPASSRLS</c>) and
/// <c>ConnectionStrings:Owner</c> (<c>tcms_owner</c>, the migrator's role only). Neither has a default in
/// any <c>appsettings*.json</c>: they come from the environment (<c>ConnectionStrings__App</c>), and
/// <see cref="ConnectionStringValidator"/> refuses a missing one at startup.
/// </summary>
public sealed class TcmsConnectionStrings
{
    public const string SectionName = "ConnectionStrings";

    public string App { get; init; } = string.Empty;

    public string Owner { get; init; } = string.Empty;
}
