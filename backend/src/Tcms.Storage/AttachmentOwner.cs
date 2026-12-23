namespace Tcms.Storage;

/// <summary>
/// What an attachment hangs off — the polymorphic <c>owner_type</c> column, as a type. A new owner is a factory on
/// <see cref="Persistence.Attachment"/> and a member here, never a string at a call site: a mistyped owner in a query
/// is zero rows, silently. <see cref="AttachmentOwnerExtensions.ColumnValue"/> is the column's spelling, and a unit
/// test holds the set equal to the <c>CHECK</c> the migrations leave behind.
/// </summary>
/// <remarks>
/// The entity keeps <c>OwnerType</c> a string, deliberately: a row an operator seeded, or one written before a value
/// was retired, must stay readable on a list rather than throw while it is converted.
/// </remarks>
public enum AttachmentOwner
{
    /// <summary>A test case's definition — a spec extract, a reference screenshot, a data sheet the steps read.</summary>
    Case,

    /// <summary>Evidence for a whole execution.</summary>
    Execution,

    /// <summary>Evidence for one step of an execution: what the step looked like when it ran.</summary>
    StepResult,

    /// <summary>An image or file embedded in a documentation page.</summary>
    DocPage,

    /// <summary>The bytes behind a <c>FILE</c> artifact.</summary>
    Artifact,

    /// <summary>A file of an issue: named in its description, or attached to it.</summary>
    Issue,

    /// <summary>A file named in a comment on an issue.</summary>
    IssueComment,

    /// <summary>Uploaded and saved nowhere yet. Its owner is the uploader; a save claims it for an issue, a comment or a release check.</summary>
    Draft,

    /// <summary>Evidence of a verdict or a smoke test on a cut release.</summary>
    ReleaseCheck,

    /// <summary>Evidence of one test's result in a runbook run.</summary>
    RunResult,

    /// <summary>A file of a finding's report.</summary>
    Finding,
}
