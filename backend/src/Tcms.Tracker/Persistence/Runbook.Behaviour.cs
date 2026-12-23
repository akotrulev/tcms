namespace Tcms.Tracker.Persistence;

/// <summary>The writers of a runbook. Its first row is inserted by the first save, in SQL, so two first saves do not collide.</summary>
public sealed partial class Runbook
{
    internal void SetNotes(Guid revisionId) => NotesRevisionId = revisionId;

    /// <summary>The number of the next test. The caller holds the row's lock, so two tests never take one number.</summary>
    internal int TakeTestNumber() => NextTestNumber++;
}
