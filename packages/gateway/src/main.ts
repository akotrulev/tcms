/** `node dist/main.js`: the gateway. A configuration fault stops it with the variable's name. */
import { start } from './start.js';

try {
  const served = await start(process.env);
  for (const signal of ['SIGTERM', 'SIGINT'] as const) {
    process.once(signal, () => {
      void served.close().finally(() => process.exit(0));
    });
  }
} catch (error) {
  process.stderr.write(`tcms-gateway: ${error instanceof Error ? error.message : String(error)}\n`);
  process.exitCode = 1;
}
