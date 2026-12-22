/**
 * Issue needs on the command line — plan 042 T1: how a need prints, and what a cut leaves unmet.
 *
 * The unmet rule is plan 042 §2's: a need is unmet when the needing issue is going to testers, the
 * needed one is not, and the needed one's release is not yet cut. The server applies the same rule
 * inside the cut and its answer decides (D6); this copy is what lets the pairs be said, and
 * acknowledged by name, before anything is sent.
 */
import { mergeWaitingCell, type components } from '@tcms/client';

import { UsageError, requireArg, type CommandContext } from './context.js';
import { show, table, type Output } from './output.js';

type NeedLink = components['schemas']['NeedLink'];
type IssueNeed = components['schemas']['IssueNeed'];
type CutPreview = components['schemas']['CutPreview'];

/** A project key, then the issue's number. */
const ISSUE_KEY = /^[A-Za-z0-9]{1,10}-\d+$/;

/**
 * An issue key from a positional, refused unless it has a key's shape.
 *
 * Both keys of a need are path segments: `..` would make `DELETE /issues/{key}/needs/..` a request
 * to some other resource.
 */
export function requireIssueKey(context: CommandContext, what: string, position: number): string {
  const value = requireArg(context, what, position);
  if (!ISSUE_KEY.test(value)) throw new UsageError(`'${value}' is not an issue key. Keys look like ACME-124.`);
  return value;
}

const STAGE_WORDS = {
  NOT_IN_RELEASE: 'not in a release',
  OPEN: 'in',
  CUT: 'in testing in',
  PRODUCTION: 'in production in',
  CLOSED: 'released in',
} satisfies Record<components['schemas']['NeedStage'], string>;

/** Where the work at the other end of a need stands, as the issue page words it. */
export function whereItStands(link: NeedLink): string {
  const where = link.stage === 'NOT_IN_RELEASE'
    ? STAGE_WORDS[link.stage]
    : `${STAGE_WORDS[link.stage]} ${link.stack?.name ?? 'release'} ${show(link.version)}`;
  const tested = link.failed ? `${where} (failed testing)` : where;
  return link.mergeWaiting ? `${tested} (${mergeWaitingCell(link.mergeWaiting)})` : tested;
}

/**
 * One end's list of needs. `behind` is a word, never a colour, and it is about the **needed** end:
 * on the `Needed by` list that is the issue being shown.
 */
export function printNeeds(out: Output, heading: 'Needs' | 'Needed by', links: readonly NeedLink[]): void {
  if (links.length === 0) return;
  const behind = heading === 'Needs' ? 'behind' : 'this issue is behind';

  out.line();
  out.line(heading);
  table(out, links, [
    { header: 'KEY', value: (row) => row.key },
    { header: 'TITLE', value: (row) => row.title },
    { header: 'STACK', value: (row) => show(row.stack?.name) },
    { header: 'STATUS', value: (row) => row.status.name },
    { header: 'WHERE', value: (row) => `${whereItStands(row)}${row.behind ? ` — ${behind}` : ''}` },
  ]);
}

/** One release of a cut: what its preview showed and what is being held back from it. */
export interface CutSection {
  readonly preview: CutPreview;
  readonly holdBack: readonly string[];
}

export interface CutNeeds {
  /** Going to testers without what they need. The cut takes these only when acknowledged. */
  readonly unmet: readonly IssueNeed[];
  /** Needed work going ahead of an issue that waits in another open release. Nothing to accept. */
  readonly ahead: readonly IssueNeed[];
}

export function cutNeeds(sections: readonly CutSection[]): CutNeeds {
  const cutting = new Set(sections.map((section) => section.preview.contents.releaseId));
  // A task goes with its story, so holding the story back holds its tasks.
  const going = new Set(sections.flatMap(({ preview, holdBack }) =>
    preview.contents.issues
      .filter((issue) => !holdBack.includes(issue.key))
      .flatMap((issue) => [issue.key, ...issue.tasks.map((task) => task.key)])));
  // A link with an end in two of the releases is listed by both previews.
  const links = [...new Map(sections
    .flatMap((section) => section.preview.needs)
    .map((link) => [`${link.issue.key} ${link.needs.key}`, link])).values()];

  return {
    unmet: links.filter(({ issue, needs }) =>
      going.has(issue.key) && !going.has(needs.key)
      && (needs.stage === 'NOT_IN_RELEASE' || needs.stage === 'OPEN')),
    ahead: links.filter(({ issue, needs }) =>
      going.has(needs.key) && !going.has(issue.key)
      && issue.stage === 'OPEN' && !cutting.has(issue.releaseId ?? '')),
  };
}

const end = (link: NeedLink) => (link.stack ? `${link.key} (${link.stack.name})` : link.key);

/** `--with NAME`, quoted when a shell would split it. */
const withFlag = (name: string) => `--with ${/\s/.test(name) ? `"${name}"` : name}`;

function whyUnmet(needed: NeedLink, cutting: ReadonlySet<string>): string {
  if (needed.releaseId !== null && cutting.has(needed.releaseId)) return 'held back from this cut';
  if (needed.stage === 'OPEN') {
    return `${whereItStands(needed)}, not in this cut`
      + (needed.stack ? ` — ${withFlag(needed.stack.name)} cuts it too` : '');
  }
  // Only finished work is offered to the release: `in` would claim work that is not there.
  const finished = needed.status.kind === 'DONE' || needed.mergeWaiting !== null;
  return whereItStands(needed)
    + (finished && needed.stack ? ` — tcms issue edit ${needed.key} --release in adds it` : '');
}

/** The warnings above the confirmation, one need to a line with both keys on it. */
export function printCutNeeds(out: Output, sections: readonly CutSection[], { unmet, ahead }: CutNeeds): void {
  const cutting = new Set(sections.map((section) => section.preview.contents.releaseId));

  if (unmet.length > 0) {
    out.line('Needs something not in this cut:');
    for (const { issue, needs } of unmet) {
      out.line(`  ${end(issue)} needs ${end(needs)} — ${whyUnmet(needs, cutting)}`);
    }
  }
  if (ahead.length > 0) {
    out.line('Needed by work that is not in this cut (nothing to accept):');
    for (const { issue, needs } of ahead) {
      out.line(`  ${end(issue)} needs ${end(needs)} — it is ${whereItStands(issue)}`
        + (issue.stack ? `; ${withFlag(issue.stack.name)} cuts it too` : ''));
    }
  }
}
