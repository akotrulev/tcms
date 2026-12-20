namespace Tcms.Tenancy;

/// <summary>
/// Which company the current DI scope acts in: one company, the instance (no company, deliberately), or
/// not yet decided. A property of the scope, set once by whatever opened it — never read from a request
/// parameter, header or path segment (CLAUDE.md "Tenancy").
/// </summary>
public interface ICompanyContext
{
    /// <summary>The scope's company; null for the instance scope and for a scope nobody has set.</summary>
    Guid? CompanyId { get; }

    /// <summary>
    /// True when the scope was opened for instance-level work — sign-in, the per-company job loop, the
    /// operator verbs. Company-owned tables read zero rows here; the RLS policy and the query filter agree.
    /// </summary>
    bool IsInstance { get; }
}
