namespace Tcms.Repository.Features;

/// <summary>What <c>migrate-gherkin-source</c> did, case by case (the Java <c>GherkinBackfillReport</c>); the verb itself is plan 033's.</summary>
internal sealed record GherkinBackfillReport(bool DryRun, IReadOnlyList<GherkinBackfillReport.Entry> Entries)
{
    public enum Outcome
    {
        Migrated,
        AlreadyMigrated,
        NotMigrated,
    }

    /// <param name="Reason">Why a case was not migrated (the parser's own sentence when it refused), or "already has steps".</param>
    /// <param name="Note">Something the operator should know about a case that WAS migrated, or null.</param>
    public sealed record Entry(string CaseKey, Outcome Result, int Steps, string? Reason, string? Note)
    {
        public static Entry Migrated(string caseKey, int steps, string? note) => new(caseKey, Outcome.Migrated, steps, null, note);

        public static Entry AlreadyMigrated(string caseKey) => new(caseKey, Outcome.AlreadyMigrated, 0, "already has steps", null);

        public static Entry NotMigrated(string caseKey, string reason) => new(caseKey, Outcome.NotMigrated, 0, reason, null);
    }

    public int CountOf(Outcome outcome) => Entries.Count(entry => entry.Result == outcome);

    /// <summary>The cases the operator still has to deal with: the verb's exit status is about this number.</summary>
    public int StillOnTheBlob => CountOf(Outcome.NotMigrated);
}
