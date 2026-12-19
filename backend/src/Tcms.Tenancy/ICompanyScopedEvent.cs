namespace Tcms.Tenancy;

/// <summary>
/// Work that crosses out of the request that caused it carries its company with it — the Java
/// <c>CompanyScopedEvent</c>. Whatever runs the work opens a scope for <see cref="CompanyId"/>; it never inherits
/// the caller's (plan 025 §5).
/// </summary>
public interface ICompanyScopedEvent
{
    Guid CompanyId { get; }
}
