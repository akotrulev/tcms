namespace Tcms.Project;

/// <summary>
/// What an edit to an APPROVED artifact does (plan §6g), as <c>project_settings.edit_after_approval</c> stores it — the Java
/// <c>EditAfterApproval</c>. The contract's enum is <see cref="Tcms.Http.Contract.EditAfterApproval"/>.
/// </summary>
public static class EditAfterApprovalMode
{
    /// <summary>The approval stays and is marked stale — the default.</summary>
    public const string Retain = "RETAIN";

    /// <summary>The artifact returns to DRAFT, so approval must be re-earned.</summary>
    public const string ReReview = "RE_REVIEW";
}
