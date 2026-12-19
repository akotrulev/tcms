using Tcms.Http.Contract;
using FlakeEntity = Tcms.Repository.Persistence.CaseFlake;
using FlakeView = Tcms.Http.Contract.CaseFlake;

namespace Tcms.Repository.Cases;

/// <summary>The one rendering of a <c>case_flake</c> row, shared by the case detail and the quarantine answer so neither can name the decider differently.</summary>
internal static class FlakeViews
{
    public static FlakeView Of(FlakeEntity flake, UserRef? decider) =>
        new(
            alternations: flake.Alternations,
            caseId: flake.CaseId,
            cells: flake.Cells,
            computedAt: Wire.Instant(flake.ComputedAt),
            executions: flake.Executions,
            flakeScore: flake.FlakeScore is { } score ? (double)score : null,
            lastAlternationAt: Wire.Instant(flake.LastAlternationAt),
            quarantined: flake.Quarantined,
            quarantinedAt: Wire.Instant(flake.QuarantinedAt),
            quarantinedBy: decider,
            quarantineReason: flake.QuarantineReason,
            transitions: flake.Transitions);
}
