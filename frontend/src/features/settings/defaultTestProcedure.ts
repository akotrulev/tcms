/**
 * The built-in test procedure (spec 2026-12-20 area packs, "The prompt"), shown while a stack has
 * none of its own. The server puts a copy of its own into the prompt and does not serve it: the two
 * must say the same.
 */
export const DEFAULT_TEST_PROCEDURE = `1. Read every entry of the sheet and each issue it names, comments included.
2. Ask the tester no open question before the run: settle it from the criteria and comments, or take the written assumption and say that you did.
3. Ask the tester for the environment's address and how to sign in. Keep both on their machine.
4. For each issue that is not evidence only: write its checks, run them on that environment, note whether you used the screen or only the API, and keep screenshots or log lines.
5. For an evidence-only issue: name the test or CI run that proves it, and check that it passed.
6. Report each issue, then list the assumptions for the tester to confirm.
7. Draft bugs for the tester to read. Log nothing yourself.`;
