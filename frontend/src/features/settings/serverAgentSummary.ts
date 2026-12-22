import type { ServerAgent } from '../../api/types';

/** The server agent in one line: whether it is set up and working (AC8). */
export function serverAgentSummary(agent: ServerAgent): string {
  if (!agent.configured) return 'Not set up';
  if (agent.keyRefusedCode) return 'Key refused';
  return agent.enabled ? 'Set up and on' : 'Switched off';
}
