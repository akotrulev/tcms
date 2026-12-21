/**
 * The gateway's environment (plan 039 §2). Every required name is checked at start and a missing or
 * unusable one stops the process with its name; no value is ever put in a message.
 */
export type GatewayEnvironmentName = 'development' | 'test' | 'production';

export interface TcmsGatewayConfig {
  /** The origin the browser and outside assistants use; issuer, and the web app's origin. */
  publicUrl: string;
  /** The API's origin, without `/api/v1`. */
  apiUrl: string;
  /** The MCP server's endpoint, called verbatim. */
  mcpUrl: string;
  secret: string;
  databaseUrl: string;
  /** 32 bytes. Seals the assistant tokens held for outside assistants. */
  sealerKey: Uint8Array;
  environment: GatewayEnvironmentName;
  port: number;
  host: string;
  concurrency: number;
  /** A stub model vendor. Never in production. */
  vendorUrl?: string | undefined;
}

export class ConfigError extends Error {}

const ENVIRONMENTS: readonly string[] = ['development', 'test', 'production'];

export function readConfig(env: Readonly<Record<string, string | undefined>>): TcmsGatewayConfig {
  // Compose's `${VAR:-}` passes an empty string: empty reads as unset.
  const optional = (name: string): string | undefined => env[name]?.trim() || undefined;
  const required = (name: string): string => {
    const value = optional(name);
    if (value === undefined) throw new ConfigError(`${name} is not set.`);
    return value;
  };
  const url = (name: string, value: string): URL => {
    let parsed: URL;
    try {
      parsed = new URL(value);
    } catch {
      throw new ConfigError(`${name} is not a URL.`);
    }
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') throw new ConfigError(`${name} must be http or https.`);
    return parsed;
  };
  const origin = (name: string): string => {
    const parsed = url(name, required(name));
    if (parsed.pathname !== '/' || parsed.search !== '' || parsed.hash !== '') {
      throw new ConfigError(`${name} is an origin, with no path or query.`);
    }
    return parsed.origin;
  };
  const whole = (name: string, fallback: number, max: number): number => {
    const value = optional(name);
    if (value === undefined) return fallback;
    const parsed = Number(value);
    if (!Number.isInteger(parsed) || parsed < 1 || parsed > max) {
      throw new ConfigError(`${name} must be a whole number from 1 to ${max}.`);
    }
    return parsed;
  };

  const publicUrl = origin('TCMS_GATEWAY_PUBLIC_URL');
  const apiUrl = origin('TCMS_GATEWAY_API_URL');
  const mcpUrl = url('TCMS_GATEWAY_MCP_URL', required('TCMS_GATEWAY_MCP_URL')).href;
  const secret = required('TCMS_GATEWAY_SECRET');
  const databaseUrl = required('TCMS_GATEWAY_DATABASE_URL');
  const sealerKey = Buffer.from(required('TCMS_GATEWAY_SEALER_KEY'), 'base64');
  if (sealerKey.length !== 32) throw new ConfigError('TCMS_GATEWAY_SEALER_KEY must be the base64 of 32 bytes.');
  const environment = required('TCMS_GATEWAY_ENVIRONMENT');
  if (!ENVIRONMENTS.includes(environment)) {
    throw new ConfigError('TCMS_GATEWAY_ENVIRONMENT must be development, test or production.');
  }
  const vendor = optional('TCMS_GATEWAY_VENDOR_URL');
  if (vendor !== undefined && environment === 'production') {
    throw new ConfigError('TCMS_GATEWAY_VENDOR_URL is a stub vendor and is refused in production.');
  }

  return {
    publicUrl,
    apiUrl,
    mcpUrl,
    secret,
    databaseUrl,
    sealerKey,
    environment: environment as GatewayEnvironmentName,
    port: whole('TCMS_GATEWAY_PORT', 8787, 65_535),
    host: optional('TCMS_GATEWAY_HOST') ?? '127.0.0.1',
    concurrency: whole('TCMS_GATEWAY_CONCURRENCY', 2, 32),
    ...(vendor === undefined ? {} : { vendorUrl: url('TCMS_GATEWAY_VENDOR_URL', vendor).origin }),
  };
}
