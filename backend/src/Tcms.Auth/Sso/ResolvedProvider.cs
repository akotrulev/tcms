namespace Tcms.Auth.Sso;

/// <summary>
/// What <c>tcms_resolve_identity_provider</c> answers: a company and a lifecycle flag, and nothing else. <see cref="Enabled"/>
/// is <em>returned</em> rather than filtered on, so a disabled provider refuses on the same line as every other cause.
/// </summary>
internal sealed record ResolvedProvider(Guid CompanyId, string IssuerUri, string? ClientId, bool Enabled);
