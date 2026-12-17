using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// The audit trail's page — the contract's inline <c>PageMeta</c> + <c>items</c> response (no named schema to generate
/// from), the Java <c>AuditEventPageView</c>. <see cref="Total"/> counts the filter, not the page.
/// </summary>
public sealed record AuditEventPage(IReadOnlyList<AuditEvent> Items, int Page, int Size, int Total);
