namespace Tcms.Auth.Ldap;

/// <summary>A directory sign-in: the address the directory is searched by, and the person's own directory password.</summary>
internal sealed record DirectoryLoginBody(string? Email, string? Password, bool? RememberMe);
