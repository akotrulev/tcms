/** The addresses the Ship room and the proof map link to, each carrying the stack on screen. */

export type BoardShow = 'to-test' | 'blocked' | 'no-case';

export function boardPath(projectId: string, stackId: string, show?: BoardShow): string {
  return `/projects/${projectId}/board?stack=${stackId}${show ? `&show=${show}` : ''}`;
}

/** The Board with the story's drawer open. */
export function storyPath(projectId: string, stackId: string, issueKey: string): string {
  return `${boardPath(projectId, stackId)}&issue=${encodeURIComponent(issueKey)}`;
}

export function shipRoomPath(projectId: string, stackId: string | undefined): string {
  return `/projects/${projectId}/ship-room${stackId ? `?stack=${stackId}` : ''}`;
}

export function proofPath(projectId: string, stackId: string): string {
  return `/projects/${projectId}/ship-room/proof?stack=${stackId}`;
}

export function releasePath(projectId: string, releaseId: string): string {
  return `/projects/${projectId}/releases/${releaseId}`;
}
