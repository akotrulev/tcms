namespace Tcms.Integration.Persistence;

/// <summary>The row that lets a delivery find its company before there is one (plan 038): the hook id and the company, nothing more.</summary>
public sealed partial class GithubHookLookup
{
    internal static GithubHookLookup For(Guid hookId, Guid companyId) => new() { HookId = hookId, CompanyId = companyId };
}
