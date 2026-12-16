namespace Tcms.Storage;

/// <summary>
/// What an attachment hangs off — <c>V1</c>'s polymorphic <c>owner_type</c>, as a type. A new owner is a factory on
/// <see cref="Persistence.Attachment"/> and a member here, never a string at a call site: a mistyped owner in a query
/// is zero rows, silently. <see cref="AttachmentOwnerExtensions.ColumnValue"/> is the column's spelling, and a unit
/// test holds the set equal to <c>V1</c>'s <c>CHECK</c>.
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
}
