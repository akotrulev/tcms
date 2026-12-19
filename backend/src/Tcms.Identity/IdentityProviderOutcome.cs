using ContractProvider = Tcms.Http.Contract.IdentityProvider;

namespace Tcms.Identity;

/// <summary>What a provider administration call came to — the Java <c>IdentityProviderService.Outcome</c>.</summary>
internal abstract record IdentityProviderOutcome
{
    private IdentityProviderOutcome()
    {
    }

    /// <summary>The caller does not hold <c>company:idp</c> in this company.</summary>
    public sealed record Forbidden : IdentityProviderOutcome;

    /// <summary>No such provider in this company — including another company's, which RLS never shows.</summary>
    public sealed record NotFound : IdentityProviderOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : IdentityProviderOutcome;

    public sealed record Registered(ContractProvider View) : IdentityProviderOutcome;

    public sealed record Saved(ContractProvider View) : IdentityProviderOutcome;

    public sealed record Listed(IReadOnlyList<ContractProvider> Views) : IdentityProviderOutcome;

    public sealed record Domains(IReadOnlyList<string> Claimed) : IdentityProviderOutcome;
}
