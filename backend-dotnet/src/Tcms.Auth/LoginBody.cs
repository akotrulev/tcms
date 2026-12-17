namespace Tcms.Auth;

/// <summary>
/// <c>POST /auth/login</c>'s body — an inline schema in the contract, so it has no generated record. <see cref="RememberMe"/>
/// is nullable: the contract defaults it, and absent is not false.
/// </summary>
internal sealed record LoginBody(string? Email, string? Password, bool? RememberMe);
