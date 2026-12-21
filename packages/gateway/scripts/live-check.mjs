// Proves one key test and one tool-using turn against the vendor LIVE_PROVIDER / LIVE_MODEL / LIVE_KEY name.
//   npm run build && LIVE_PROVIDER=openai LIVE_MODEL=<id> LIVE_KEY=<key> npm run live-check
//   npm run live-check -- --dry-run        (a loopback stub; reaches no vendor, needs no key)
// Exit: 0 pass, 1 a check failed, 2 bad usage or configuration. The key is never printed.
import { main } from '../dist/index.js';

process.exitCode = await main(process.env, process.argv.slice(2), (line) => console.log(line));
