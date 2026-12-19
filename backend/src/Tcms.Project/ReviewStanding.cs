namespace Tcms.Project;

/// <summary>
/// Where a status ladder just put its artifact, as far as review is concerned — the Java <c>ReviewStanding</c>. Each ladder
/// maps its own status enum onto this (plans 027, 028), because those enums live in modules <c>Tcms.Project</c> cannot see.
/// </summary>
public enum ReviewStanding
{
    /// <summary>Anywhere but in review or approved: a draft, a deprecated case, a started plan.</summary>
    OutsideReview,

    InReview,

    Approved,
}
