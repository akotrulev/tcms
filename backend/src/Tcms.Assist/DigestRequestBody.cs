namespace Tcms.Assist;

/// <summary><c>DigestRequestInput</c> as received: the period is read as text, so only the three spellings pass.</summary>
internal sealed record DigestRequestBody(string? Since);
