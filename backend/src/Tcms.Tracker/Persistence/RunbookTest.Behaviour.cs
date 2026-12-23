using System.Globalization;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of a runbook test. Its text is a revision's; this row says which one and how the test is run.</summary>
public sealed partial class RunbookTest
{
    /// <summary><c>T&lt;n&gt;</c>.</summary>
    internal string Key => "T" + Number.ToString(CultureInfo.InvariantCulture);

    internal static RunbookTest Create(
        Guid id,
        Guid companyId,
        Guid runbookId,
        int number,
        Guid revisionId,
        Guid? stackId,
        bool everyRun,
        bool retired,
        DateTimeOffset now)
    {
        var test = new RunbookTest { Id = id, CompanyId = companyId, RunbookId = runbookId, Number = number };
        test.Save(revisionId, stackId, everyRun, retired, now);
        return test;
    }

    /// <summary>The whole test as a save sends it. A test that stays retired keeps when it was retired.</summary>
    internal void Save(Guid revisionId, Guid? stackId, bool everyRun, bool retired, DateTimeOffset now)
    {
        RevisionId = revisionId;
        StackId = stackId;
        EveryRun = everyRun;
        RetiredAt = retired ? RetiredAt ?? now.UtcDateTime : null;
    }
}
