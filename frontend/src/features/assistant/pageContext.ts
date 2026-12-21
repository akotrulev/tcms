import { matchPath } from 'react-router-dom';
import type { PageContext } from './gatewayClient';

/** The record pages the assistant is told about (AC2). Any other screen sends no `page`. */
const PAGES: readonly (readonly [string, PageContext['kind'], string])[] = [
  ['/issues/:key', 'issue', 'key'],
  ['/projects/:projectId/cases/:caseId/*', 'case', 'caseId'],
  ['/projects/:projectId/runs/:runId/*', 'run', 'runId'],
  ['/projects/:projectId/docs/:pageId/*', 'document', 'pageId'],
];

/** `cases/new` and `cases/import` are screens, not cases. */
const NOT_RECORDS: readonly string[] = ['new', 'import'];

export function pageContextOf(pathname: string): PageContext | null {
  for (const [path, kind, param] of PAGES) {
    const id = matchPath(path, pathname)?.params[param];
    if (id && !NOT_RECORDS.includes(id)) return { kind, params: { [param]: id } };
  }
  return null;
}

/** The project the address is inside, if it is inside one. */
export function projectOf(pathname: string): string | undefined {
  return matchPath('/projects/:projectId/*', pathname)?.params.projectId;
}
