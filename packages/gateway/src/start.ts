/**
 * Process start: configuration, the database, the model list, then the listener.
 */
import { systemClock, type Logger } from '@akotrulev/core';
import { serve, type ServedGateway } from '@akotrulev/gateway';
import { createTelemetry } from '@akotrulev/telemetry';

import { ApiError, createTcmsApi, type AssistModel, type TcmsApi } from './api.js';
import { readConfig } from './config.js';
import { createTcmsGateway } from './gateway.js';
import { postgresBackend, type GatewayBackend } from './stores.js';
import { startTracing } from './tracing.js';

const RETRY_MS = 2_000;

/** One JSON line per event on stderr: codes and ids, which is all Anvil passes a logger. */
export function jsonLogger(write: (line: string) => void = (line) => process.stderr.write(line)): Logger {
  const at = (level: string) => (fields: object, message?: string) =>
    write(`${JSON.stringify({ level, ...fields, ...(message ? { message } : {}) })}\n`);
  return { debug: at('debug'), info: at('info'), warn: at('warn'), error: at('error') };
}

/** Asks until the API answers: it may still be starting, and there is nothing to serve without models. */
export async function fetchModels(api: TcmsApi, secret: string, logger: Logger, retryMs = RETRY_MS): Promise<AssistModel[]> {
  for (;;) {
    try {
      const models = await api.models(secret);
      if (models.length > 0) return models;
      logger.warn({ event: 'gateway.models.empty' });
    } catch (error) {
      logger.warn({ event: 'gateway.models.unavailable', status: error instanceof ApiError ? error.status : 0 });
    }
    await new Promise((resolve) => setTimeout(resolve, retryMs));
  }
}

export interface StartDeps {
  logger?: Logger;
  backend?: (databaseUrl: string) => Promise<GatewayBackend>;
  retryMs?: number;
}

export async function start(
  env: Readonly<Record<string, string | undefined>>,
  deps: StartDeps = {},
): Promise<ServedGateway> {
  const config = readConfig(env);
  const logger = deps.logger ?? jsonLogger();
  const stopTracing = startTracing(env);
  const backend = await (deps.backend ?? ((url) => postgresBackend(url, systemClock)))(config.databaseUrl);
  const models = await fetchModels(createTcmsApi(config.apiUrl), config.secret, logger, deps.retryMs);
  const gateway = createTcmsGateway({ config, backend, models, logger, telemetry: createTelemetry() });
  const served = await serve(gateway, { port: config.port, host: config.host });
  logger.info({ event: 'gateway.listening', port: config.port });
  gateway.jobs.start();
  return {
    url: served.url,
    close: async () => {
      await gateway.jobs.stop();
      await served.close();
      await backend.close();
      await stopTracing();
    },
  };
}
