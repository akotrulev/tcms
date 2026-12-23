namespace Tcms.Storage;

public static class AttachmentOwnerExtensions
{
    /// <summary>The <c>owner_type</c> value, spelled as the schema's <c>CHECK</c> spells it.</summary>
    public static string ColumnValue(this AttachmentOwner owner) => owner switch
    {
        AttachmentOwner.Case => "CASE",
        AttachmentOwner.Execution => "EXECUTION",
        AttachmentOwner.StepResult => "STEP_RESULT",
        AttachmentOwner.DocPage => "DOC_PAGE",
        AttachmentOwner.Artifact => "ARTIFACT",
        AttachmentOwner.Issue => "ISSUE",
        AttachmentOwner.IssueComment => "ISSUE_COMMENT",
        AttachmentOwner.Draft => "DRAFT",
        AttachmentOwner.ReleaseCheck => "RELEASE_CHECK",
        AttachmentOwner.RunResult => "RUN_RESULT",
        AttachmentOwner.Finding => "FINDING",
        _ => throw new ArgumentOutOfRangeException(nameof(owner), owner, "Not an attachment owner."),
    };
}
