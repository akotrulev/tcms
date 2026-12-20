namespace Tcms.Auth.Sso;

/// <summary>One row of <c>tcms_resolve_providers_for_domain</c>: a live sign-in route, with no company id and no name.</summary>
internal sealed record ProviderChoice(Guid ProviderId, string DisplayName, string Kind);
