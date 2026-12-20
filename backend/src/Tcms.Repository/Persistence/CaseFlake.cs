using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseFlake.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// Per-case flake evidence (DERIVED, plan §6l) and quarantine decision (AUTHORED, plan §6c) in one row. The two halves are kept apart by the ON CONFLICT set-list rather than by two tables: the recompute names the seven derived columns and the quarantine write names the four authored ones, so neither can blank the other. No lock_version — the quarantine toggle is a single-writer transition from one action, not two screens racing over a form (report_job&apos;s shape, not test_case&apos;s).
/// </summary>
public sealed partial class CaseFlake : ICompanyOwned
{
    private CaseFlake()
    {
    }

    public Guid CaseId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public int Executions { get; private set; }

    /// <summary>
    /// Adjacent pairs of outcomes inside a cell — the DENOMINATOR of flake_score, and never the execution count. A case with six results spread over six cells has six executions and zero transitions, because nothing in it ever ran twice under the same conditions.
    /// </summary>
    public int Transitions { get; private set; }

    /// <summary>
    /// How many of those adjacent pairs changed between a pass and a FAILED. Non-outcomes — BLOCKED, SKIPPED, RETEST, UNTESTED — are removed from the sequence BEFORE the pairs are formed, which is not the same as ignoring them: a blocked run between two passes would otherwise read as two alternations (pass-&gt;blocked, blocked-&gt;pass) and score a perfectly stable test at 1.0. This is R7&apos;s &quot;a pass and a BLOCK is not an inconsistency&quot; rule applied to a sequence.
    /// </summary>
    public int Alternations { get; private set; }

    /// <summary>
    /// How many (configuration, case version) cells contributed. Flakiness is scoped to ONE cell (plan §6l): &quot;alternation across versions is just change, and reporting it as flake is a false signal.&quot; Stored so a reader can tell a test that flaps on one browser from one that flaps on five.
    /// </summary>
    public int Cells { get; private set; }

    /// <summary>
    /// alternations / transitions, in [0,1] — or NULL below the evidence floor, which is a DIFFERENT claim from 0.0. Two results that went pass then fail score 1.0 on any ratio definition and that is noise, not a flake; 0.0 means &quot;evidently stable&quot; and NULL means &quot;not enough evidence to say&quot;. Collapsing the two is the confident zero §95&apos;s usage_count and §100&apos;s exit criteria both record. The counts behind it are stored either way so a reader can see WHY there is no score. Bounded window (tcms.case-flake.window) for §120&apos;s reason: an unbounded score can never go false, so a test that flaked last spring and has been solid since stays flagged for ever with nothing anybody can do about it.
    /// </summary>
    public decimal? FlakeScore { get; private set; }

    public DateTime? LastAlternationAt { get; private set; }

    public DateTime ComputedAt { get; private set; }

    public bool Quarantined { get; private set; }

    public DateTime? QuarantinedAt { get; private set; }

    public Guid? QuarantinedBy { get; private set; }

    /// <summary>
    /// Required whenever quarantined — see case_flake_quarantine_complete. Gated on case:edit, which Automation Service deliberately does NOT hold (roles spec §6b): a leaked CI token can post results and cannot quarantine a test to stop its own red results from gating. Same argument §117 made for automation_key_mapping, and the reason this is not gated on result:submit.
    /// </summary>
    public string? QuarantineReason { get; private set; }
}
