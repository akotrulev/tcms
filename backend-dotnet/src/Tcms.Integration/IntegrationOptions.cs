namespace Tcms.Integration;

/// <summary>
/// The key every integration credential is sealed with — <c>Tcms:Integration:SecretKey</c>, base64 of exactly 32 bytes
/// (<c>openssl rand -base64 32</c>), required with no default (plan 029 D5). The Java <c>IntegrationProperties</c>. It is not
/// <c>identity</c>'s provider key, so a rotation reaches one subsystem.
/// </summary>
internal sealed class IntegrationOptions
{
    public const string SectionName = "Tcms:Integration";

    public const int KeyLengthBytes = 32;

    public string SecretKey { get; set; } = string.Empty;
}
