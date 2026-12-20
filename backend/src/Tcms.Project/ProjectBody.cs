namespace Tcms.Project;

/// <summary>
/// <c>POST /projects</c>'s body, read loosely: the contract's <c>ProjectInput</c> binds an unknown colour as a framework
/// 400 and a missing key as null-in-a-non-null, where the Java files each as a field error. Any other member (a smuggled
/// <c>companyId</c>) is ignored: the company is the session's.
/// </summary>
public sealed record ProjectBody(
    string? Key, string? Name, string? Description, Guid? ClientId, string? Color, Guid? FirstManagerId);
