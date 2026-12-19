namespace Tcms.Tenancy;

/// <summary>
/// The scoped <see cref="ICompanyContext"/>, set exactly once: by the authentication middleware (plan 2),
/// by the job scope (B5), or by an operator verb.
/// </summary>
/// <remarks>
/// The Java <c>CompanyContext</c> was a <c>ThreadLocal</c> behind a scope guard that restored the previous
/// value. Here the DI scope is the guard: the value dies with the scope, and nothing outlives it. It is
/// deliberately not an <c>AsyncLocal</c>, which would flow into child tasks — the leak the Java refused to
/// make inheritable (plan 025 §5).
/// </remarks>
public sealed class CompanyContext : ICompanyContext
{
    private bool isSet;

    public Guid? CompanyId { get; private set; }

    public bool IsInstance { get; private set; }

    /// <summary>Acts in <paramref name="companyId"/> for the rest of the scope.</summary>
    /// <exception cref="ArgumentException">The id is empty.</exception>
    /// <exception cref="InvalidOperationException">The scope already has a company or is the instance scope.</exception>
    public void EnterCompany(Guid companyId)
    {
        if (companyId == Guid.Empty)
        {
            throw new ArgumentException("A company id is never empty.", nameof(companyId));
        }

        MarkSet();
        CompanyId = companyId;
    }

    /// <summary>Acts with no company for the rest of the scope, on purpose.</summary>
    /// <exception cref="InvalidOperationException">The scope already has a company or is the instance scope.</exception>
    public void EnterInstance()
    {
        MarkSet();
        IsInstance = true;
    }

    private void MarkSet()
    {
        if (isSet)
        {
            throw new InvalidOperationException(
                "This scope's company context is already set. It is set once, when the scope opens; open a new scope to act elsewhere.");
        }

        isSet = true;
    }
}
