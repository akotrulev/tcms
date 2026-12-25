import { useCallback } from 'react';
import { useLocation, useParams } from 'react-router-dom';
import { useAssist, useProjects } from '../api/queries';
import type { CompanyModule, Project } from '../api/types';
import { useModules } from '../auth/useModules';
import { useCan, useCanInCompany } from '../auth/useCan';
import { NAV, gateKeys, isFolder, type NavEntry, type NavGate, type NavItem, type NavZone } from './nav';

/**
 * The gate behaviour the shell's navigation is drawn from — carried over **unchanged** from the
 * rail (021 D-h), which is the part that had to not drift:
 *
 *   - a row with no gate is listed for everybody (§31, disable-don't-hide);
 *   - a gated row is ABSENT rather than disabled — the nine recorded exceptions, each argued in
 *     `nav.ts` at the entry that carries it;
 *   - the verdict comes from `can()`, which fails **closed while pending** and **open when
 *     `/me/permissions` itself failed** (an entry wrongly shown leads to a page that refuses; an
 *     entry wrongly hidden takes an administrator's own screens away with nothing to say why).
 *
 * Two hooks rather than one with a scope argument, because the two read different endpoints'
 * answers — a COMPANY-scope question asked of a project (or the reverse) is answered confidently
 * and wrongly. `NavGate.scope` is what stops an entry asking the wrong one. Both are warm: every
 * screen already fetches `/me/permissions`.
 */
export function useNavGates(
  activeProjectId: string | undefined,
): (gate: NavGate | undefined) => boolean {
  const projectGate = useCan(activeProjectId);
  const companyGate = useCanInCompany();

  return (gate) => {
    if (!gate) return true;
    return (gate.scope === 'company' ? companyGate : projectGate).canAny(gateKeys(gate));
  };
}

/** What an entry needs of the instance and the company before anybody is offered it. */
export interface Offering {
  needsAi?: boolean;
  module?: CompanyModule;
}

/** Whether AI is on for an entry that needs it, and the company has the entry's module (050). */
export function useOffered(): (entry: Offering) => boolean {
  const aiOn = useAssist().data?.enabled === true;
  const modules = useModules();
  return useCallback(
    (entry) => (!entry.needsAi || aiOn) && (!entry.module || modules.isOn(entry.module)),
    [aiOn, modules],
  );
}

/**
 * An entry survives its own gate; **a folder whose every child is hidden is itself hidden** — a
 * folder that opens onto nothing advertises exactly the screens the permissions exist to withhold.
 */
export function visibleEntries(
  zone: NavZone,
  allows: (gate: NavGate | undefined) => boolean,
  offered: (entry: Offering) => boolean,
): NavEntry[] {
  return zone.entries.flatMap<NavEntry>((entry) => {
    if (!isFolder(entry)) return allows(entry.gate) && offered(entry) ? [entry] : [];
    const items = entry.items.filter((child) => allows(child.gate) && offered(child));
    return items.length ? [{ ...entry, items }] : [];
  });
}

/**
 * Which project the shell is currently framed by, and the list to switch between.
 *
 * A `projectId` in the URL is not evidence that the project exists: `/projects/1/cases` must not
 * render a complete project that was never there. `ProjectGuard` diverts a wrong address before
 * the pages render; this is the other half, because the shell draws outside the routed area and
 * would otherwise still be asserting it while the not-found screen says the opposite.
 *
 * An address that names no project frames the first one that is not archived, and the first one only
 * when all are. An archived project the address names is still the one framed.
 */
export function useActiveProject(): { projects: Project[]; activeProjectId: string | undefined } {
  const { projectId } = useParams();
  const projects = useProjects();

  const known = projects.data?.some((p) => p.id === projectId) ?? true;
  const fallback = projects.data?.find((p) => !p.archived) ?? projects.data?.[0];

  return {
    projects: projects.data ?? [],
    activeProjectId: (known ? projectId : undefined) ?? fallback?.id,
  };
}

export const navTestId = (label: string) => `Nav.Link.${label.replace(/[^A-Za-z]/g, '')}`;

/**
 * The project zone as the top bar and the bottom bar both draw it: the `primary` tabs, then what More
 * holds (`overflow`: the other tabs, which fold into it on a narrow bar, and the `more` entries).
 */
export function useProjectNav(projectId: string) {
  const { pathname } = useLocation();
  const allows = useNavGates(projectId);
  const offered = useOffered();
  const listed = useProjects().data?.some((project) => project.id === projectId) ?? false;

  const zone = NAV.find((candidate) => candidate.id === 'project');
  const entries = zone
    ? visibleEntries(zone, allows, offered).filter((entry): entry is NavItem => !isFolder(entry))
    : [];
  const primary = entries.filter((entry) => entry.primary);
  const folded = entries.filter((entry) => !entry.primary && entry.placement === 'tab');
  const more = entries.filter((entry) => entry.placement === 'more');

  const isCurrent = (item: NavItem) => {
    const to = item.to(projectId);
    return item.end ? pathname === to : pathname === to || pathname.startsWith(`${to}/`);
  };

  return {
    primary,
    folded,
    overflow: [...folded, ...more],
    isCurrent,
    activeInMore: more.find(isCurrent),
    activeFolded: folded.find(isCurrent),
    /** The project is one the caller was listed, so a read about it may be made. */
    listed,
  };
}
