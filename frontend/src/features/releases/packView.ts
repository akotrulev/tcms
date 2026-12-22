/** Plan 044, S2 — what the pack view draws, worked out from the pack: no React and no requests. */
import type {
  AiJob,
  AiJobWaitingReason,
  PackEntry,
  PackEntryInput,
  PackIssue,
  PackQuestion,
} from '../../api/types';
import { packMarkLabels } from '../../lib/labels';

/** The contract's limits on a sheet entry and on the tester note. */
export const ENTRY_LIMIT = 20_000;
export const QUESTION_LIMIT = 500;
export const QUESTIONS_LIMIT = 10;
export const PACK_NOTE_LIMIT = 2_000;

/** What **Write by hand** starts from: the five headings. */
export const ENTRY_TEMPLATE =
  '**Was**\n\n\n**Now**\n\n\n**Example**\n\n\n**Check**\n- \n\n**Where to see it**\n1. ';

/** One part of a release. A null `areaId` is "No area". */
export interface PartAddress {
  areaId: string | null;
  part: number;
}

/** `?area=<id|none>&part=<n>`. A part that is not a whole number from 1 reads as the first. */
export function readPart(params: URLSearchParams): PartAddress {
  const area = params.get('area');
  const part = Number(params.get('part'));
  return {
    areaId: area === null || area === '' || area === 'none' ? null : area,
    part: Number.isInteger(part) && part > 0 ? part : 1,
  };
}

export function packPath(projectId: string, releaseId: string, { areaId, part }: PartAddress): string {
  const query = new URLSearchParams({ area: areaId ?? 'none', part: String(part) });
  return `/projects/${projectId}/releases/${releaseId}/pack?${query}`;
}

/** The `subjectKey` of the part's writing jobs. */
export const partKey = ({ areaId, part }: PartAddress) => `${areaId ?? 'none'}:${part}`;

export type PartWriting =
  | { state: 'writing' }
  | { state: 'waiting'; reason: AiJobWaitingReason | null };

/** Whether this part's entries are being written or wait for somebody, or neither. */
export function partWriting(jobs: readonly AiJob[]): PartWriting | null {
  if (jobs.some((job) => job.state === 'QUEUED' || job.state === 'RUNNING')) {
    return { state: 'writing' };
  }
  const waiting = jobs.find((job) => job.state === 'WAITING');
  return waiting ? { state: 'waiting', reason: waiting.waitingReason } : null;
}

/** What a part's header says of its sheet: one of these at a time. */
export type SheetState =
  | PartWriting
  | { state: 'failed'; jobId: string }
  | { state: 'written'; written: number; total: number }
  | { state: 'unwritten' };

/** `jobs` are the part's writing jobs, newest first. A failure counts only while it is the newest. */
export function sheetState(jobs: readonly AiJob[], written: number, total: number): SheetState {
  const writing = partWriting(jobs);
  if (writing) return writing;
  const [newest] = jobs;
  if (newest?.state === 'FAILED') return { state: 'failed', jobId: newest.id };
  return written > 0 ? { state: 'written', written, total } : { state: 'unwritten' };
}

/** Those with something to run, and those closed by evidence; an unwritten issue is to run. */
export function splitByEvidence(issues: readonly PackIssue[]) {
  return {
    toRun: issues.filter((issue) => !issue.entry?.evidenceOnly),
    evidenceOnly: issues.filter((issue) => issue.entry?.evidenceOnly),
  };
}

export interface OpenQuestion extends PackQuestion {
  /** Stable within one read of the pack. */
  id: string;
  issueKey: string;
}

/** Every question of the part, in the issues' order. */
export function openQuestions(issues: readonly PackIssue[]): OpenQuestion[] {
  return issues.flatMap((issue) =>
    (issue.entry?.questions ?? []).map((asked, position) => ({
      ...asked,
      id: `${issue.key}:${position}`,
      issueKey: issue.key,
    })),
  );
}

export type EntryMark = keyof typeof packMarkLabels;

export function entryMarks(entry: PackEntry): EntryMark[] {
  return (Object.keys(packMarkLabels) as EntryMark[]).filter((mark) => entry[mark]);
}

export interface DraftQuestion extends PackQuestion {
  /** A row's own identity while it is edited. */
  id: number;
}

/** An entry being edited. It is never refreshed from a later read. */
export interface EntryDraft {
  body: string;
  questions: DraftQuestion[];
  evidenceOnly: boolean;
  /** The version the person has been shown; null for a first write. */
  lockVersion: number | null;
  /** What somebody else saved while this was open. */
  theirs: PackEntry | null;
  refusal: string | null;
}

export function draftOf(entry: PackEntry | null): EntryDraft {
  return {
    body: entry?.body ?? ENTRY_TEMPLATE,
    questions: (entry?.questions ?? []).map((asked, id) => ({ ...asked, id })),
    evidenceOnly: entry?.evidenceOnly ?? false,
    lockVersion: entry?.lockVersion ?? null,
    theirs: null,
    refusal: null,
  };
}

const blank = (text: string) => text.trim() === '';

/** A row nothing was typed in is not a question. */
const askedRows = (questions: readonly DraftQuestion[]) =>
  questions.filter((row) => !blank(row.question) || !blank(row.assume));

/** Why Save waits, or null when it need not. */
export function draftBlocker({ body, questions }: EntryDraft): string | null {
  if (blank(body)) return 'Write what to check.';
  if (body.trim() === ENTRY_TEMPLATE.trim()) return 'Fill in the headings.';
  if (body.trim().length > ENTRY_LIMIT) return 'The text is over 20,000 characters.';
  const rows = askedRows(questions);
  if (rows.some((row) => blank(row.question) || blank(row.assume))) {
    return 'Give each question its assumption.';
  }
  if (rows.some((row) => [row.question, row.assume].some((text) => text.trim().length > QUESTION_LIMIT))) {
    return 'A question or an assumption is over 500 characters.';
  }
  if (rows.length > QUESTIONS_LIMIT) return 'An entry holds at most 10 questions.';
  return null;
}

/** The entry as typed. No `materialVersion`: a person writes from the material as it is at the save. */
export function draftInput({ body, questions, evidenceOnly, lockVersion }: EntryDraft): PackEntryInput {
  return {
    body,
    questions: askedRows(questions).map(({ question, assume }) => ({ question, assume })),
    evidenceOnly,
    ...(lockVersion !== null && { lockVersion }),
  };
}
