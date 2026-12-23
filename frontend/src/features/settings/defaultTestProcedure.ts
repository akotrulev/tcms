/**
 * The built-in test procedure (specs 2026-12-20 area packs and runbooks and runs, "The prompt"), shown while a stack has
 * none of its own. The server puts a copy of its own into the prompt and does not serve it: the two
 * must say the same.
 */
export const DEFAULT_TEST_PROCEDURE = `1. Read every entry of the sheet and each issue it names, comments included; write any missing entry.
2. Read the runbook. Settle each open question from the criteria and comments, or take the written assumption and record it in the run.
3. Ask the tester for the environment's address and how to sign in. Keep both on their machine.
4. Start the run with the build and the environment's name.
5. Extend the runbook: every check of every issue that is not evidence only is carried by a test; change the tests the release made wrong; mark core flows "every run"; add what you learned about setting up, and known problems, to the notes.
6. Show the tester the new and changed tests and wait for their go.
7. Run every test that carries an issue of this part and every "every run" test of this stack. Report each as it finishes, with files for what a screen showed.
8. Finish: evidence-only issues, assumptions with the tester's answers, deviations, what stays changed.
9. Draft bugs for the tester to read. Log nothing yourself.`;
