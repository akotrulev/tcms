/** Plan 046, S2 — the findings list's filters: read from the address, turned into the query. */
import type { FindingFilters, FindingKind, FindingStatus } from '../../api/types';
import { findingKindLabels, findingStatusLabels } from '../../lib/labels';

/** The status filter's "any status"; its absence means To verify. */
export const ALL = 'all';
export const MINE = 'mine';
export const NOBODY = 'nobody';
/** The area filter's "No area". */
export const NONE = 'none';
export const PAGE_SIZE = 50;

export interface FindingListFilters {
  status: FindingStatus | typeof ALL;
  kind: FindingKind | '';
  /** {@link MINE}, {@link NOBODY}, a person's id or nothing. */
  owner: string;
  area: string;
  stack: string;
  /** From 0. */
  page: number;
}

export function readFindingFilters(params: URLSearchParams): FindingListFilters {
  const status = params.get('status') ?? '';
  const kind = params.get('kind') ?? '';
  const page = Number(params.get('page') ?? '0');
  return {
    status:
      status === ALL ? ALL : Object.hasOwn(findingStatusLabels, status) ? (status as FindingStatus) : 'OPEN',
    kind: Object.hasOwn(findingKindLabels, kind) ? (kind as FindingKind) : '',
    owner: params.get('owner') ?? '',
    area: params.get('area') ?? '',
    stack: params.get('stack') ?? '',
    page: Number.isInteger(page) && page > 0 ? page : 0,
  };
}

export function queryOf(
  filters: FindingListFilters,
  releaseId: string,
  me: string | undefined,
): FindingFilters {
  const { status, kind, owner, area, stack, page } = filters;
  return {
    releaseId,
    status: status === ALL ? undefined : status,
    kind: kind || undefined,
    ownerId: owner === NOBODY ? undefined : owner === MINE ? me : owner || undefined,
    unowned: owner === NOBODY ? true : undefined,
    areaId: area === NONE ? undefined : area || undefined,
    noArea: area === NONE ? true : undefined,
    stackId: stack || undefined,
    page: page || undefined,
    size: PAGE_SIZE,
  };
}
