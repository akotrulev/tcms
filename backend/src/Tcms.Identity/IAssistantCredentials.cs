using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// The short credential an assistant works with (plan 039). Declared here and implemented by <c>Tcms.Auth</c>, which owns the
/// signing key. It names a token row, so the API treats it as a token: capped by it, rate limited by it, audited as it.
/// </summary>
public interface IAssistantCredentials
{
    /// <summary>A credential for <paramref name="userId"/> in <paramref name="companyId"/>, bounded by the row <paramref name="tokenId"/>.</summary>
    AssistantCredential Issue(Guid userId, Guid companyId, Guid tokenId);
}
