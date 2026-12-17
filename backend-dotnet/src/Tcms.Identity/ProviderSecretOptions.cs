namespace Tcms.Identity;

/// <summary>
/// The key every identity provider's client secret and bind password is sealed with — <c>Tcms:Auth:ProviderSecretKey</c>,
/// base64 of exactly 32 bytes (<c>openssl rand -base64 32</c>), required with no default (plan 026 D4, §5). The Java
/// <c>ProviderSecretProperties</c>.
/// </summary>
public sealed class ProviderSecretOptions
{
    public const string SectionName = "Tcms:Auth";

    public const int KeyLengthBytes = 32;

    public string ProviderSecretKey { get; set; } = string.Empty;
}
