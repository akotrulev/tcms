/**
 * Where the gateway keeps OAuth state, the usage record and counters: its own schema, `gateway`,
 * which `V24` creates. Conversations are never among them (AC25): they stay in memory, so the two
 * Anvil migrations that would make tables able to hold text are left out.
 */
import type { Clock, CounterStore, UsageLedger } from '@akotrulev/core';
import type { OAuthStores } from '@akotrulev/oauth';
import {
  createPostgresCounterStore,
  createPostgresOAuthStores,
  createPostgresUsageLedger,
  packagedMigrations,
  pgSqlClient,
  runMigrations,
} from '@akotrulev/store-postgres';
import pg from 'pg';

export interface GatewayBackend {
  oauth: OAuthStores;
  ledger: UsageLedger;
  counters: CounterStore;
  close(): Promise<void>;
}

/** Counters, usage record and the three OAuth files; not `0010_conversations` or `0020_memories`. */
const MIGRATIONS = /^0(030|040|100|110|120)_/;

export async function postgresBackend(databaseUrl: string, clock: Clock): Promise<GatewayBackend> {
  const pool = new pg.Pool({ connectionString: databaseUrl, options: '-c search_path=gateway' });
  // An idle connection the server drops must not take the process with it; the next query reconnects.
  pool.on('error', () => {});
  const client = pgSqlClient(pool);
  try {
    const migrations = (await packagedMigrations()).filter((migration) => MIGRATIONS.test(migration.id));
    await runMigrations(client, { migrations });
  } catch (error) {
    await pool.end();
    throw error;
  }
  return {
    oauth: createPostgresOAuthStores({ client, clock }),
    ledger: createPostgresUsageLedger({ client }),
    counters: createPostgresCounterStore({ client }),
    close: () => pool.end(),
  };
}
