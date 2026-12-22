# Test Basis — Test and close a cut release (043)

**Sources**: `docs/specs/2026-12-20-test-and-close-a-release-design.md` (spec, sha256 `ef646ab59463`);
`docs/plans/043-test-and-close-a-release.md` §2, D1–D14; `docs/test-plans/043-test-and-close-a-release.md` v1;
`docs/specs/openapi.yaml` (C1's operations and schemas, uncommitted when read); `#observed` code at `2083052f`:
`backend/src/Tcms.Tracker/Releases/ReleaseMembership.cs`, `backend/src/Tcms.Tracker/Issues/CloseGuard.cs`.
**Scope**: verdicts and their history and files, test and area states, counts and filters, key lists, must-test,
Start testing, the production mark, the smoke test, closing and carry-over, needs at those steps, the reads, CLI and
MCP. Out: the spec's "Out" list (F11, F12, F14, F16, F17, deploying, notifications).
**Analyzed**: 2026-12-22 · **Status**: draft — Q-1…Q-12 below wait for the spec owner.

## 1. Summary

A tester records passed, failed or not tested on each issue of a cut release. A failure sends the issue back to
Working. The release is marked in production, smoke tested and closed; closing moves what still fails to the stack's
next release and freezes the rest.

The rules, tables, states, fields, error codes and journeys are the spec's `## Data flow`, `## Error handling`,
`## API surface`, `## Data model`, `## Experience` and plan §2. They are not copied here; the suite's Worked numbers
W-1, W-2, W-8 and W-9 restate the four tables as literals.

## 2. Actors

| Actor | Can here |
|---|---|
| Member, Manager, Company Admin (session) | everything: verdicts, must-test, start, production, smoke, close |
| A person's assistant (token) | read; mark must-test; unmark it only off a cut release; start an area |
| CI credential | read on the issue; mark must-test; no release reads (Q-1) |
| No grant · another company | `404` |

## 3. Risk

**H** (P1): the close and joint steps (final, all or nothing), must-test, smoke test and needs blockers, verdict and
evidence never overwritten, person-only writes, isolation, derived states. **M** (P2): screen state, filters on their
own, connection edges with no money or data loss.

## 8. Connections

**Built from:** docs and contract (thin): `docs/business-model/` has no events, shared-data or invariants files.
Ids `X-1`…`X-10` are local to this basis.

| Id | Kind | Connection | Source |
|---|---|---|---|
| X-1 | trigger chain | verdict → status mover → board column, "in the release" effect, history; refused move keeps the verdict | spec "Data flow"; `ReleaseMembership.cs` `#observed` |
| X-2 | trigger chain | close → carried issues and tasks to the open release, part cleared, history, audit, `issues_changed` | plan §2 "Close" |
| X-3 | shared data | latest check → need `failed` and `behind`; production stage | spec "Needs"; plan §2 |
| X-4 | shared data | attachment owner `RELEASE_CHECK`; drafts; issue attachment paths | spec "Changed" |
| X-5 | readers | card `failedIn`, issue `verdicts`, agent `failedVerdict`, release list, CLI, MCP | contract |
| X-6 | foreign trigger | a status change or merged pull request on a failed issue | spec "The fix"; 038 |
| X-7 | foreign trigger | stack or release change, include, exclude, delete of a cut or carried issue | AC5, error table |
| X-8 | foreign trigger | an area or audience correction moves the issue between release areas; its checks follow the issue | contract `getReleaseContents` |
| X-9 | foreign trigger | a cut of the next release while closing | plan §2 "Close" (`FOR SHARE`) |
| X-10 | invariant | a closed release gains no check, mark, file or area change | AC18 |

## Open questions & flags

| Id | Question | Designed against | TP |
|---|---|---|---|
| Q-1 | AC4 says CI reads verdicts; the release reads need `project:contribute` | CI reads them on the issue only | OQ5 |
| Q-2 | CI lacks `project:contribute`, so does a person-only write answer it `person-required`? | `#assumption`: yes, the spec | OQ2 |
| Q-3 | "No `project:contribute` → `403`": no human role that sees a project lacks it | `404` without a grant | OQ3 |
| Q-4 | In **By person** and the list, do ready-to-re-test and not-tested issues count under failed, left, or neither? | no case asserts them; W-4 has none | OQ8 |
| Q-5 | A close moves the failed issues out, so the closed release counts `failed` 0 and `carried` holds them. Should AC20's "how many failed" include the carried ones? | the contract: counts are of the issues still in the release | — |
| Q-6 | Copied keys: a space after the comma, the order on the web, and what an empty list does | number order, `#assumption`; spacing not asserted on the web | — |
| Q-7 | A refused pass "says why": which field or words? | the verdict and unchanged status only | OQ7 |
| Q-8 | Two closes of one release at once | `#assumption`: the second gets `release-frozen` (row lock) | OQ13 |
| Q-9 | A carried issue deleted or taken out of every release: does it leave `carried`? | `#assumption`: yes | OQ14 |
| Q-10 | Does a joint step write one audit row per release, and a clear `release.verdict_recorded`? | `#assumption`: yes to both | — |
| Q-11 | A status entered at the very instant of the check | Failed; not reachable by hand, B2's unit test | OQ9 |
| Q-12 | The steps compare the keys not passed. A verdict that turns a listed To test issue into Failed keeps the set and changes its fate from "stays" to "moves". Is that "the list changed" (AC16)? | `open question`: TC-CLOSE-060 | — |
