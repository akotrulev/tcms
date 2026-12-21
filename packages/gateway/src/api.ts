/**
 * The few calls the gateway makes to the TCMS API itself. The tools reach the API through the MCP
 * server; this is only who somebody is, the credential exchange, the model list and the AI jobs.
 *
 * An error carries a status and nothing else: no URL, header or body, so no credential can travel in one.
 */
export interface AssistModel {
  provider: 'anthropic' | 'openai' | 'google' | 'openrouter';
  id: string;
  label: string;
}

export interface AssistantCredential {
  token: string;
  expiresAt: string;
}

export interface CurrentAssistant {
  tokenId: string;
  name: string;
  projectId: string | null;
}

export type Payer = 'PERSON' | 'SERVER_AGENT';

export interface AiJobRun {
  leaseId: string;
  jobId: string;
  kind: string;
  instructions: string;
  input: Record<string, unknown>;
  tools: string[];
  credential: AssistantCredential;
  maxSteps: number;
  maxTokens: number;
  deadline: string;
}

/** The server agent's claim carries its model and key; the key is held for the run and never logged. */
export interface AiJobClaimed extends AiJobRun {
  provider: AssistModel['provider'];
  model: string;
  apiKey: string;
}

export interface AiJobResult {
  outcome: 'DONE' | 'FAILED' | 'RETRY' | 'KEY_REFUSED';
  errorCode?: string;
  summary?: string;
  model: string;
  inputTokens: number;
  outputTokens: number;
}

export class ApiError extends Error {
  readonly status: number;
  constructor(status: number) {
    super(`TCMS API answered ${status}`);
    this.status = status;
  }
}

export interface TcmsApi {
  /** `null` when the API refuses the bearer. */
  me(bearer: string): Promise<{ id: string } | null>;
  openSession(session: string, projectId: string | undefined): Promise<AssistantCredential>;
  /** `null` for anything that is not a live assistant token. */
  currentAssistant(bearer: string): Promise<CurrentAssistant | null>;
  revokeCurrentAssistant(bearer: string): Promise<void>;
  models(gatewaySecret: string): Promise<AssistModel[]>;
  /** `null` when nothing may run now. */
  claimNextJob(gatewaySecret: string): Promise<AiJobClaimed | null>;
  claimJob(session: string, projectId: string, jobId: string): Promise<AiJobRun>;
  reportResult(gatewaySecret: string, leaseId: string, result: AiJobResult): Promise<void>;
}

const TIMEOUT_MS = 10_000;

export function createTcmsApi(apiUrl: string, fetcher: typeof fetch = fetch): TcmsApi {
  async function call(method: string, path: string, bearer: string, body?: unknown): Promise<Response> {
    const response = await fetcher(`${apiUrl}/api/v1${path}`, {
      method,
      redirect: 'error',
      signal: AbortSignal.timeout(TIMEOUT_MS),
      headers: {
        authorization: `Bearer ${bearer}`,
        ...(body === undefined ? {} : { 'content-type': 'application/json' }),
      },
      ...(body === undefined ? {} : { body: JSON.stringify(body) }),
    });
    if (!response.ok) throw new ApiError(response.status);
    return response;
  }
  const refusedIsNull = async <T>(read: () => Promise<T>): Promise<T | null> => {
    try {
      return await read();
    } catch (error) {
      if (error instanceof ApiError && (error.status === 401 || error.status === 403)) return null;
      throw error;
    }
  };

  return {
    me: (bearer) => refusedIsNull(async () => (await (await call('GET', '/me', bearer)).json()) as { id: string }),
    openSession: async (session, projectId) =>
      (await (await call('POST', '/assist/sessions', session, projectId ? { projectId } : {})).json()) as AssistantCredential,
    currentAssistant: (bearer) =>
      refusedIsNull(async () => (await (await call('GET', '/me/assistants/current', bearer)).json()) as CurrentAssistant),
    revokeCurrentAssistant: async (bearer) => {
      await call('DELETE', '/me/assistants/current', bearer);
    },
    models: async (secret) => (await (await call('GET', '/assist/gateway/models', secret)).json()) as AssistModel[],
    claimNextJob: async (secret) => {
      const response = await call('POST', '/assist/gateway/jobs/claim', secret);
      return response.status === 204 ? null : ((await response.json()) as AiJobClaimed);
    },
    claimJob: async (session, projectId, jobId) =>
      (await (await call('POST', `/projects/${projectId}/ai-jobs/${jobId}/claim`, session)).json()) as AiJobRun,
    reportResult: async (secret, leaseId, result) => {
      await call('POST', `/assist/gateway/leases/${encodeURIComponent(leaseId)}/result`, secret, result);
    },
  };
}
