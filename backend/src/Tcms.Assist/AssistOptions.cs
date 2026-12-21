namespace Tcms.Assist;

/// <summary>
/// Connect AI's instance settings, bound from <see cref="SectionName"/> and refused on start by <see cref="AssistOptionsValidator"/>.
/// Off by default: nothing below is read until <see cref="Enabled"/> is set, and the two secrets have no default at all.
/// </summary>
public sealed class AssistOptions
{
    public const string SectionName = "Tcms:Assist";

    /// <summary>Whether this instance offers AI. Off, every operation but <c>GET /assist</c> answers <c>404</c>.</summary>
    public bool Enabled { get; set; }

    /// <summary>The bearer that opens the gateway's routes and nothing else. Required when enabled, at least 32 characters.</summary>
    public string? GatewaySecret { get; set; }

    /// <summary>The base64 of 32 bytes that seals a server agent's key. Required when enabled.</summary>
    public string? SecretKey { get; set; }

    /// <summary>The models a key may be saved against, in the order a picker shows them. Seeded in <c>appsettings.json</c>.</summary>
    public List<AssistModelOption> Models { get; set; } = [];
}

/// <summary>One entry of <see cref="AssistOptions.Models"/>; a person or server agent picks a model by <c>Provider</c> and <c>Id</c>.</summary>
public sealed class AssistModelOption
{
    public string Provider { get; set; } = string.Empty;

    public string Id { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;
}
