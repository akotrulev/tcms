namespace Tcms.Tenancy;

/// <summary>
/// The database was reached from a scope whose company nobody set. The Java answer to this was zero rows
/// from RLS, silently; here it is this exception, before any SQL runs (plan 025 §5, D7). Set the scope's
/// <see cref="CompanyContext"/> — to the session's company, or to the instance for instance-level work.
/// </summary>
public sealed class CompanyContextMissingException : InvalidOperationException
{
    private const string Missing =
        "No company context is set for this scope. Company-owned data is never reached without one: set it "
        + "from the authenticated session, from the job's company, or to the instance for instance-level work.";

    public CompanyContextMissingException()
        : base(Missing)
    {
    }
}
