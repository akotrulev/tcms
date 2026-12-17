namespace Tcms.Identity;

/// <summary>A replace of the company's claimed domain set; absent is the empty set.</summary>
internal sealed record EmailDomainsBody(IReadOnlyList<string?>? Domains);
