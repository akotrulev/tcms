import { useProjectBudgetBurn } from '../../api/queries';
import { DataRegion } from '../../components/DataRegion';
import { Panel } from '../../components/PageHeader';
import { formatHours } from '../../lib/format';
import { BurnMeter } from '../billing/BudgetPanel';

/* The ids keep the name of the Overview this panel came from (plan 051, AC25). */
const TEST_ID = 'ProjectOverview';

/**
 * `project-overview.html`'s **Budget burn** panel — *"hours, no rates"*, and never a currency.
 *
 * <h2>Nothing on this panel can carry money, because nothing on the endpoint does</h2>
 *
 * `GET /projects/{projectId}/budget-burn` is gated on `project:read` and `BudgetBurn` has **no
 * `amount` and no `currency` member at all** (019 D-h). That is what makes it safe for the one
 * reader who may call no other endpoint in the billing module: there is nothing here to withhold,
 * so gating a project's own ceiling behind a money key would only hide it from the people
 * delivering against it. The mockup's own copy is the statement — *"A Manager sees the
 * ceiling and the burn. What an hour costs is Finance's, and is not on this page."*
 *
 * A `MONEY`-basis budget therefore reaches this panel as a **percentage alone**: `budgetHours` is
 * null, the hours line shows what has been approved and no ceiling beside it, and the meter carries
 * the burn. `money.ts` is not imported here, and reaching for it would mean reaching for the wrong
 * hook.
 *
 * <h2>No budget is no panel, and that is not a deficiency</h2>
 *
 * `basis: null` is a project nobody has set a ceiling on — the common case, and the state
 * `billing.html`'s internal project is in. It draws nothing: no empty card, no warning tone, no
 * *set a budget* prompt (019 D-p). A **failed** read is different and does render, because a panel
 * that vanished on an outage would be indistinguishable from a project that has no budget, and
 * this screen would then be quietly reporting a fact it does not have.
 *
 * <h2>`BurnMeter` is the Billing screen's, imported rather than redrawn</h2>
 *
 * An overrun must not look one way here and another to Finance. 102% is a nearly-full bar with a
 * red tail on both screens, `null` reads as *unknown* rather than as zero on both, and neither
 * clamps at 100 — clamping hides the one row that matters.
 */
export function BudgetBurnPanel({ projectId }: { projectId: string }) {
  const burn = useProjectBudgetBurn(projectId);

  // Nothing to draw and nothing to report: no ceiling set, or the answer has not arrived and a
  // card that appeared and then vanished would move what is around it.
  if (burn.isPending || burn.data?.basis === null) return null;

  return (
    <Panel flush title="Budget burn" hint="hours, no rates" testId={`${TEST_ID}.Budget`}>
      <DataRegion
        testId={`${TEST_ID}.Budget.Region`}
        state={{ ...burn, refetch: () => void burn.refetch() }}
      >
        {(data) => (
          <div className="flex flex-col gap-2.5 px-3.5 py-3">
            <div className="flex items-center justify-between gap-3">
              <span className="text-[12px] text-ink-3">Approved hours</span>
              <span
                className="font-mono text-[13px] tabular-nums text-ink"
                data-testid={`${TEST_ID}.Budget.Hours`}
              >
                {/*
                  `418h / 600h` for an hours ceiling; `418h` alone for a money one, where the
                  ceiling is a figure this page may not carry. Not `418h / —`: an em dash in a
                  ratio reads as a number that failed to load rather than as one that is Finance's.
                */}
                {data.budgetHours === null ?
                  formatHours(data.approvedHours)
                : `${formatHours(data.approvedHours)} / ${formatHours(data.budgetHours)}`}
              </span>
            </div>

            <BurnMeter percent={data.burnPercent} hasBudget testId={`${TEST_ID}.Budget.Meter`} />

            <p className="m-0 text-[11.5px] leading-[1.5] text-ink-4">
              A Manager sees the ceiling and the burn. What an hour costs is Finance&rsquo;s,
              and is not on this page.
            </p>
          </div>
        )}
      </DataRegion>
    </Panel>
  );
}
