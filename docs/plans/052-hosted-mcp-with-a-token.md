# 052 — The hosted MCP server, with a token, from any network — plan (2026-12-26)

**Goal:** Anyone holding a valid TCMS API token points an MCP host at
`https://clearstep.TAILNET.ts.net/mcp` and works, from any network, with nothing to install. The
sign-in stays what it is today: the token in the `Authorization` header.

**Status:** The MCP server runs on the lab since 2026-12-26 (H1) and answers on the public address; the owner's
token connects from the development Mac. T1 and O1 are built, G1 ran the whole set green, and DOC1 wrote the guides
and the delivery note. Next: H2 (the owner).
**Unverified:** the same from a phone hotspot; O1's Caddyfile on the lab (H2), tried only in a local Caddy against
stubs; T1's `404` on the lab; that a host reconnects to the lab's server after a restart (D7 tried Claude Code against
a stub); a host other than Claude Code; a browser sign-in and a token at one address on a running installation; D9's
timeout on GitHub's runner; screenshots.

**Test design:** none, no `TD` or `Q` tasks. No product rule changes: a token's reach, expiry and
revocation stay the API's. T1 and O1 each write their own tests.
**Coverage floor:** not measured. `packages/` has no coverage provider and the plan adds one branch, which
T1 tests on both sides.

## 1. What already exists, and what is missing

| Need | Today | Gap |
|---|---|---|
| The address answers on the public internet | Yes. Tailscale Funnel forwards `tcp/443` to Caddy; `/` answers `200` on the public address (checked 2026-12-26) | None |
| `/mcp` reaches the MCP server | The lab's live Caddyfile sends it to `127.0.0.1:8081` | Nothing listens there: `502` |
| The MCP server runs | Service `mcp` in `deploy/compose.prod.yaml`, profiles `mcp` and `assist`; its image is built for every version | `COMPOSE_PROFILES` is not set on the lab, so the container was never created (H1) |
| It is updated with the backend | The `lab` job in `.github/workflows/deploy.yml` pulls the active profiles' images and waits for `mcp` to be healthy | None, once the profile is on |
| Only a valid token gets in | `packages/mcp/src/http.ts` asks the API who the token is and re-checks it on every request; the API allows 600 requests a minute per token | None |
| A dropped session recovers by itself | A lost session's `POST` answers `400`. MCP needs `404` before a client starts a new session | Every deploy and every 30 idle minutes strands the client until it reconnects by hand (T1) |
| It survives the next Caddyfile install | The repository's `deploy/shanks/Caddyfile` (plan 039 D33) answers `404` on `/mcp`, or sends it to the gateway, which wants a browser sign-in | Installing that file ends token access (O1) |
| The app shows how to connect | Connect an assistant, the token dialog and `/help/mcp` already print this address and header | None: they become true again |

## 2. How a request travels

```
MCP host, any network
  -> clearstep.TAILNET.ts.net:443   Tailscale Funnel, raw TCP
  -> Caddy on 127.0.0.1:443            TLS ends here; bodies capped at 1 MB
  -> mcp on 127.0.0.1:8081             one session per connection, bound to the token that opened it
  -> backend:8080                      decides who the token is and what it may do
```

Port 8081 is published on the host's loopback only, so Caddy is the one way in.

## 3. The edge rule

`/mcp` serves two kinds of caller at one address. The token's prefix, `tcms_`
(`backend/src/Tcms.Identity/ApiTokenSecrets.cs`), tells them apart.

| `TCMS_ASSIST_ROUTES` | `Authorization` | Goes to |
|---|---|---|
| off (the lab today) | anything, or nothing | the MCP server, which answers `401` without a valid token |
| on | `Bearer tcms_…` | the MCP server |
| on | anything else, or nothing | the gateway (browser sign-in, plan 039) |

```caddyfile
(mcp_upstream) {
	request_body {
		max_size 1MB
	}
	reverse_proxy 127.0.0.1:8081 {
		flush_interval -1
	}
}

(mcp_off) {
	import mcp_upstream
}

(mcp_on) {
	@api_token header_regexp Authorization (?i)^Bearer\s+tcms_
	handle @api_token {
		import mcp_upstream
	}
	handle {
		import gateway_on
	}
}
```

In the site block, `import gateway_path /mcp` becomes:

```caddyfile
	handle /mcp {
		import mcp_{$TCMS_ASSIST_ROUTES:off}
	}
```

The prefix only picks the door. A made-up `tcms_` value still gets `401` from the MCP server.

## 4. Decisions

**D1 — The existing public address, not a second Tailscale node.** The FlexInvest MCP is public
through Funnel too, from a Tailscale container with its own name (`fi-mcp`). TCMS already has a name with
Funnel on.

| Option | Verdict | Why |
|---|---|---|
| `clearstep…/mcp` through Caddy | **Taken** | Already public; the app already prints it; one certificate |
| A Tailscale container with its own name | Rejected | A second name, key and certificate, and every setup snippet in the app would be wrong |

**D2 — Tokens go straight to the MCP server.** This supersedes 039 D33's "`/mcp` has no direct route", on
the owner's decision (2026-12-26): keep the token sign-in. Browser sign-in is not removed. It takes every
other request once AI is switched on. Teaching the gateway to accept tokens was rejected: more code, and
token access would then depend on AI being on.

**D3 — Every valid token may connect: a person's, an assistant's and a CI credential.** The API is already
public and accepts all three, so `/mcp` adds no reach.

**D4 — No new rate limit or session cap.** The API limits each token, the edge and the server cap a body
at 1 MB, and the container is capped at 384 MB and restarts by itself. Accepted cost: a valid token could
open enough sessions to restart it, which drops everyone's session; T1 makes that recover by itself.

**D5 — The lab only.** Production's Caddyfile is not in this repository.

**D6 (2026-12-26, H1) — The running version was redeployed, not `master`.** H1 step 3 deploys `master`. Its CI
run was red, and a dispatched deploy skips that gate. Taken: re-run the last job of the green run for
`db7d5fbd`, the version already on the lab, whose MCP image existed. It added the container and nothing else.

**D7 (2026-12-26, T1) — The plain `404` body stays.** T1's note asks whether a client reconnects on it. Claude
Code 2.1.358 was run against a stub server that forgot its session after one call: on `404`, with this body or
with JSON-RPC `-32001`, it reconnected and finished the same call; on the old `400` that call failed first.
Other MCP clients were not tried.

**D8 (2026-12-26, O1) — The new test skips where `deploy/shanks/` is absent.** The plan asks for a text check in
the way of `packages/gateway/src/edge.test.ts`. That file's suite does not run on the public copy, but
`packages/mcp`'s does, and the public copy has no `deploy/shanks/`
(`scripts/publish-public/strip-paths.txt`): read as written, the test would turn public CI red. Taken: skip the
suite when the folder is absent. A renamed or deleted Caddyfile still fails here. It also reads the file without
its comment lines, so a struck-out directive counts for nothing.

**D9 (2026-12-26, G1) — The `cli` and `mcp` suites wait 30 s for a test, as `client` does.** G1 fixes what its
gate finds, and the gate is green on this Mac; the red is on GitHub's runner only (`packages` job of run
51992218262, 2eb63c55): 17 tests in `cli` and 11 in `mcp`, each `Test timed out in 5000ms`. Each was the first
test in its file to reach the `fetch` double, which parses `openapi.yaml` once per file: here about 310 ms, of
which 215–290 ms is the parse, and a few ms for the tests after it. Why the runner took over 16 times as long was
not measured; its host was running the backend build at the time. Nothing under `packages/` had changed since the
last green run (the coordinating session's reading). Taken, on the coordinating session's decision:
`testTimeout: 30_000` in both `vitest.config.ts` files; no test skipped, weakened or retried. Parsing the document
once per run instead is a change to the harness and was not made.

**D10 (2026-12-26, DOC1) — A third guide was written.** DOC1 names two guides. `identity-access.md` was at the doc
lint's limit of 2,500 words, so the additions did not fit. Taken: invitations, sign-in, passwords and company setup
moved to `docs/business-model/areas/signing-in.md`; no heading a delivery note links to moved. Trimming the guide
instead would have dropped facts. `connect-ai.md`, also near the limit, was trimmed, because delivery notes link into
its tasks.

**D11 (2026-12-26, DOC1) — The server does not ask the API about the token on every request.** §1 says it does. The
code asks when a session opens; a later request is only checked for presenting the same token
(`packages/mcp/src/http.ts:110`), and revocation and expiry are refused by the API on each call a tool makes. So a
revoked token keeps its open session, and every call that reaches the API is refused. The guides follow the code.

## Answered questions (2026-12-26)

**O1 — Tokens, browser sign-in, or both? Keep the current token sign-in; the goal is reach from any network.**

## Open questions

None.

## 5. Tasks

### H1 — Switch the MCP server on, on the lab

**Stack:** `human` · **Agent:** `human` · **Owner:** the repository owner
**Deliverable:** From a network that is not home Wi-Fi, with Tailscale off, `claude mcp list` shows `tcms`
connected with a new token.
**Depends on:** —
**Budget:** ~10 minutes, plus one deploy.
**Gate: none** — a change on the lab; steps 4–6 are its check.

1. In the app, revoke the token that was pasted into a terminal on 2026-12-26 and issue a new one.
2. See whether the profile is set, and add it if nothing is printed:
   ```bash
   ssh shanks "sudo sed -n '/^COMPOSE_PROFILES=/p' /etc/tcms/tcms.env"
   ssh shanks "sudo sed -i '\$a COMPOSE_PROFILES=mcp' /etc/tcms/tcms.env"
   ```
3. Deploy. A push to `master` does it; without one:
   ```bash
   export GH_TOKEN=$(gh auth token -u akotrulev)
   SHA=$(gh api repos/akotrulev/tcms/commits/master --jq '.sha[0:8]')
   gh workflow run deploy.yml -R akotrulev/tcms --ref master -f version=g$SHA -f target=lab
   unset GH_TOKEN
   ```
   Do not run `docker compose up` by hand: only the deploy job is signed in to the image registry.
4. `ssh shanks "sudo docker inspect -f '{{.State.Health.Status}}' tcms-mcp-1"` prints `healthy`.
5. On a phone hotspot with Tailscale off, this answers `401` with `www-authenticate: Bearer`:
   ```bash
   curl -i -X POST https://clearstep.TAILNET.ts.net/mcp -H 'Content-Type: application/json' \
     -H 'Accept: application/json, text/event-stream' \
     -d '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"probe","version":"0"}}}'
   ```
6. In the project that will use it: `claude mcp remove tcms -s local`, then the setup command the app
   prints, then `claude mcp list`.

**Undo:** `ssh shanks "sudo docker rm -f tcms-mcp-1"`, then
`ssh shanks "sudo sed -i '/^COMPOSE_PROFILES=mcp$/d' /etc/tcms/tcms.env"`.

- **Not in H1:** installing the Caddyfile (H2). The live one already routes `/mcp`.
- **As built (2026-12-26):** done by the coordinating session, on the owner's word. `COMPOSE_PROFILES=mcp` was added;
  the deploy differed (D6). `tcms-mcp-1` is healthy on `gdb7d5fbd`. Through Funnel's public address, `/mcp`
  answers `401` with `www-authenticate: Bearer` to no token and `401` to a made-up one, and `/` answers `200`.
  That was asked of the public address directly, not from a phone hotspot. Left for the owner: revoking the old
  token, and steps 5 and 6 with a new one.
- **As built, the owner's part (2026-12-26):** the owner revoked the old token. After that, `claude mcp get tcms` in
  this project showed `Connected` to the public address with the owner's current token, asked from the
  development Mac. **Unverified:** the same from a phone hotspot with Tailscale off (step 5's place).

### T1 — A lost session answers 404, so the client reconnects by itself

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** A `POST` to `/mcp` naming a session the server does not hold answers `404`; an
`initialize` carrying such an id still opens a new session.
**Depends on:** —
**Budget:** ~50k — CLAUDE.md 25k, this plan 7k, `http.ts` and `http.test.ts` 10k, writes and output 8k.
**Gate: own tests** — in `packages/`: `npm run build`, `npm run lint -w @tcms/mcp`,
`npx -w @tcms/mcp vitest run src/http.test.ts`.

- `packages/mcp/src/http.ts`, `handle()`: where a body that is not an `initialize` is refused, answer
  `fail(res, 404, 'No such session')` when the request carried an `mcp-session-id`, and keep the `400`
  when it carried none. Say why in a comment: MCP tells a client to start a new session on `404` only.
- `packages/mcp/src/http.test.ts`, in `describe('the endpoint')`: a `tools/list` with a made-up id gets
  `404`; an `initialize` with a made-up id gets `200` and a different id. The test
  `refuses a POST that is not an initialize and names no session` stays as it is.
- **Not in T1:** keeping sessions across a restart, and the 30-minute idle limit.
- **As built (2026-12-26):** as planned. `handle()` answers `404` `No such session` to a `POST` that is not an
  `initialize` and names a session it does not hold (`packages/mcp/src/http.ts:133`), and keeps the `400`
  with no id. Two tests in `describe('the endpoint')` (`packages/mcp/src/http.test.ts:289`, `:308`); the
  `404` one failed on the old code with `400`. Build and lint exit 0, `http.test.ts` 15 passed. The built
  `dist/main.js --http`, restarted against a stub API, answered the old id `404` and an `initialize`
  carrying it `200` with a new id. **Unverified:** that an MCP host then reconnects by itself. No host was
  run; the SDK's own client (1.32.1) does not, it raises the `404` to its caller. To check once this code
  is on the lab: restart `mcp` under an open Claude Code session and call a tool.

### O1 — The Caddyfile routes a token to the MCP server

**Stack:** `infra` · **Agent:** `devops-engineer`
**Deliverable:** `deploy/shanks/Caddyfile` routes `/mcp` as §3's table says and adapts with
`TCMS_ASSIST_ROUTES` off and on; the operator documents say the same.
**Depends on:** T1 (both build `packages/`).
**Budget:** ~75k — CLAUDE.md 25k, this plan 7k, Caddyfile 12k, compose and operator docs 14k, writes and
output 17k.
**Gate: own tests** — in `packages/`: `npm run build`, `npm run lint -w @tcms/mcp`,
`npx -w @tcms/mcp vitest run src/edge.test.ts`,
`npx -w @tcms/client vitest run src/test/citedFiles.test.ts`. From the root, for `off` and for `on`:
`docker run --rm -e TCMS_ASSIST_ROUTES=<value> -v "$PWD/deploy/shanks/Caddyfile:/etc/caddy/Caddyfile:ro" caddy:2.11.4 caddy adapt --config /etc/caddy/Caddyfile`.

- `deploy/shanks/Caddyfile`: add §3's three snippets beside `(gateway_path)` and replace
  `import gateway_path /mcp`. Strike the comments that say nothing at the edge reaches `mcp`, with
  "→ superseded (plan 052 D2)".
- New `packages/mcp/src/edge.test.ts`: a text check in the way of `packages/gateway/src/edge.test.ts`. It
  asserts that `/mcp` imports `mcp_{$TCMS_ASSIST_ROUTES:off}`, that `mcp_upstream` proxies to
  `127.0.0.1:8081` with a 1 MB cap, that `mcp_on` matches `(?i)^Bearer\s+tcms_`, and that its other arm
  imports `gateway_on`. It is in `packages/mcp` because that suite needs no registry token.
- `deploy/compose.prod.yaml`: correct the `mcp` service's header comment. Comments only.
- `deploy/shanks/provision-host.sh`: write `COMPOSE_PROFILES=mcp` in the new-box env file, so a rebuilt
  lab has it. An existing env file is never touched.
- `deploy/README.md`, "Switching AI on": `COMPOSE_PROFILES` changes from `mcp` to `assist`, which starts
  both; tokens keep working on `/mcp`; **Off again** removes `gateway` only and sets the line back to
  `mcp`. Today's text also removes `mcp`, which would end token access.
- `docs/specs/client-distribution.md`, the hosted section: on for the lab since this plan; the undo is H1's.
- **Not in O1:** installing the file on the lab (H2), and any gateway code.
- **As built (2026-12-26):** §3's snippets are `(mcp_upstream)`, `(mcp_off)` and `(mcp_on)`
  (`deploy/shanks/Caddyfile:127`), and `handle /mcp` (`:273`) replaces `import gateway_path /mcp`; every other
  `gateway_path` line stays. `packages/mcp/src/edge.test.ts` has 4 tests (the plan's four assertions, and that
  `mcp_off` proxies here), and differs as D8 says. `COMPOSE_PROFILES=mcp` is in the new-box env file
  (`deploy/shanks/provision-host.sh:515`). `compose.prod.yaml`: comments only, its resolved model is unchanged.
  In `deploy/README.md`, **Off again** also has `up -d` run, so the backend reads that AI is off.
  Build and lint exit 0, `edge.test.ts` 4 passed, `citedFiles.test.ts` 3 passed, `caddy adapt` exits 0 with the
  routes `off` and `on`. Beyond the gate, the unmodified file ran in Caddy 2.11.4 with stubs on 8081 and 8787:
  each row of §3's table reached its upstream (`POST`, `GET`, `DELETE`), and a 1.1 MB body got `413`. A public
  copy built from a scratch clone skips the 4 tests and passes `citedFiles.test.ts`. .NET, for the two suites that
  read `deploy/`: `Tcms.Server.UnitTests` 304 passed; `Tcms.Storage.UnitTests` 176 passed and 1 failed,
  `StorageRegistrationTests`, which reads no changed file: this Mac's disk is 97% full and the store refuses the
  write (`DiskNearlyFullException`). **Unverified:** the file on the lab (H2), and a real MCP server, token or
  gateway behind it.

### G1 — The whole set, once

**Stack:** `ts` · **Agent:** `tooling-engineer`
**Deliverable:** The packages and gateway suites pass together on the finished tree, and `Status:` says
what is unverified.
**Depends on:** T1, O1.
**Budget:** ~60k — CLAUDE.md 25k, this plan 7k, output 15k, fixes 13k.
**Gate: the whole set** — in `packages/`: `npm ci`, `npm run build`, `npm run lint --workspaces`,
`npm run test:run --workspaces`. In `packages/gateway/`, with
`NODE_AUTH_TOKEN=$(gh auth token -u akotrulev)` in the shell: `npm ci`, `npm run build`, `npm run lint`,
`npm test`. Then O1's two `caddy adapt` runs. No .NET or web code changed, so those suites are not run.

- Fix what it finds, reproducing each failure with the narrowest command first.
- **Not in G1:** feature work, documentation, the lab.
- **As built (2026-12-26):** the gate, from `npm ci`, on `911797a8` with D9's two config changes; nothing in it
  failed. In `packages/`: `npm ci`, `npm run build`, `npm run lint --workspaces` exit 0; `test:run` run per
  workspace, the three at once with 3 workers each, not through `--workspaces`: `cli` 27 files, 595 passed;
  `client` 22 files, 258 passed; `mcp` 34 files, 718 passed. In `packages/gateway/`: `npm ci`, `npm run build`,
  `npm run lint` exit 0; `npm test` 7 files, 166 passed, 2 skipped (`Postgres stores`,
  `packages/gateway/src/runtime.test.ts:184`, which need `TCMS_GATEWAY_TEST_ADMIN_URL`). Both `caddy adapt` runs
  exit 0. Added beyond the plan: `testTimeout: 30_000` (`packages/cli/vitest.config.ts`,
  `packages/mcp/vitest.config.ts`, D9); a temporary 6 s test passed in each package, then was removed.
  **Unverified:** the timeout on the runner, until a CI run is green.

### H2 — Install the new Caddyfile on the lab

**Stack:** `human` · **Agent:** `human` · **Owner:** the repository owner
**Deliverable:** The lab serves the repository's Caddyfile, and the site, the API and `/mcp` answer from
outside home.
**Depends on:** H1, G1.
**Budget:** ~15 minutes, with a short outage of the whole site.
**Gate: none** — a change on the lab; step 4 is its check.

Token access works without this. It is worth doing because the live file is months old: it lacks the
request timeouts, the body caps and the real visitor addresses the sign-in limits rely on.

1. Keep the old file: `ssh -t shanks 'sudo cp /etc/caddy/Caddyfile /etc/caddy/Caddyfile.before-052'`.
2. From the repository root, copy the two files over:
   ```bash
   COPYFILE_DISABLE=1 tar --no-xattrs -czf - deploy/shanks/install-caddy.sh deploy/shanks/Caddyfile \
     | ssh shanks 'mkdir -p ~/tcms-deploy && tar xzf - -C ~/tcms-deploy'
   ```
3. `ssh -t shanks 'sudo ~/tcms-deploy/deploy/shanks/install-caddy.sh'`. **Let it finish.** Caddy starts
   requiring the visitor's address before the script tells Funnel to send it; between the two, every
   connection is refused.
4. On a phone hotspot with Tailscale off: `/` answers `200`, `/api/v1/me` answers `401`, H1's `curl`
   answers `401`, and `claude mcp list` shows `tcms` connected. Then open the site with Tailscale on.

**Undo, both lines:** the old file does not accept what Funnel now sends.
```bash
ssh -t shanks 'sudo cp /etc/caddy/Caddyfile.before-052 /etc/caddy/Caddyfile && sudo systemctl restart caddy'
ssh -t shanks 'sudo tailscale funnel --bg --yes --tcp 443 tcp://127.0.0.1:443'
```

### DOC1 — The guides and the delivery note

**Stack:** `docs` · **Agent:** `documenter`
**Deliverable:** The Identity & Access and Connect AI guides say how each way of connecting works, and
`docs/deliveries/052-hosted-mcp-with-a-token.md` says what people can do now.
**Depends on:** G1.
**Budget:** ~70k — CLAUDE.md 25k, this plan 7k, two guides 15k, code re-trace 10k, writes 13k.
**Gate: own tests** — the documenter's doc lint over the documents it touched and over `docs/deliveries`.

- `docs/business-model/areas/identity-access.md`, "Connect an AI assistant": works from any network; what
  a revoked or expired token looks like; a dropped session comes back by itself.
- `docs/business-model/areas/connect-ai.md`, "Connect an outside app": the same address takes a pasted
  token, or a browser sign-in where AI is on.
- The delivery note reverses one line of `docs/deliveries/039-connect-ai.md` ("The address outside apps
  use"); say so in the new note and leave 039's as it is.
- **Not in DOC1:** operator documents (O1).
- **As built (2026-12-26):** `identity-access.md` "Connect an AI assistant" and `connect-ai.md` "Connect an outside app"
  say how each way of connecting works; the delivery note is `docs/deliveries/052-hosted-mcp-with-a-token.md` and
  says it reverses 039's line, which is unchanged. New guide `signing-in.md` (AREA-027, D10), with the glossary term
  *Tools service*, FLOW-001's references, `INDEX.md`, `system-overview.md`, `active-context.md` and the documenter's
  cache. The dropped session is worded within D7: Claude Code 2.1.358 against a stand-in, other hosts not tried.
  Read in the code and written in the guides beyond the task's three facts: a token that sees more than one project
  acts in none (`packages/mcp/src/session.ts:293`); the assistants screen shows no expiry
  (`backend/src/Tcms.Identity/AssistantService.cs:72`); a delete asks the person first, and a host that cannot ask is
  refused (`packages/mcp/src/server.ts:242`); an unrevoked assistant keeps its name
  (`backend/src/Tcms.Identity/ApiTokenService.cs:163`). Where the code differs from §1, D11. Gate: `doc-lint.py`, 0
  errors on each document written, on `--dir docs/business-model` and on `--dir docs/deliveries`; its `fact-kept`
  lines for `identity-access.md` are the statements now in `signing-in.md`. **Unverified:** nothing was run, on the
  lab or here; screenshots are pending.

## Close-out — every task

Before you stop, in this order, in this file. Another task may be running in this working tree:
re-read this file immediately before these edits, and touch only your own task block, your own prompt
block and the line that says which have landed.

1. **As built** — append a dated `**As built (YYYY-MM-DD):**` bullet to your task block: what differed
   from the plan, the ids and names you assigned, what is built but unverified, and the `file:line` or
   command output that proves the deliverable exists. Never edit an earlier note.
2. **Decisions** — where you built something differently from the plan, append a dated `D<n>` to
   `## Decisions` with both readings. A divergence is recorded, never absorbed.
3. **The blocks below yours** — rewrite, in place, every prompt block whose assumptions your work
   changed (a renamed file, a changed signature, a moved gate), and write any block left
   `Blocked on <your id>` from what you now know.
4. **Status** — rewrite the header `**Status:**` line: what is built, what is next, what is built but
   unverified. When a task is running beside you, leave it: the next task that waits for you rewrites it.
5. **Commit the work** — the code, its tests and these plan edits together, on the current branch (under
   Plan Queue, the plan's branch in its worktree; never check out the default branch), adding only your
   own files, by path — never `git add -A`. Your prompt block is still in the plan.
6. **Merge, gate task only** — if you are the task that ran the whole set and this plan runs on its own
   branch, merge the default branch into it now, resolve every conflict by keeping both sides' rows,
   re-run the failing suites if code conflicted, and commit the merge, so the plan merges back cleanly
   and the documentation task after you documents the merged code.
7. **Your own block** — only now delete it, and update the line above the blocks that says which have
   landed, in a follow-up commit of its own: `docs: delete <id>'s prompt (<plan>)`. Do not stop between
   the two commits. Stopping mid-task: keep it, with a `Picking up from:` line. Blocked: keep it, naming
   the blocker and its owner. When the queue says other tasks of this plan are running beside you, do
   not commit, stash, reset or check out at all: make this deletion your last edit, and the queue
   commits the work and the deletion together.
8. **Filing** — if your deletion left no blocks, rewrite `**Status:**` one final time (what the plan
   delivered, what is still unverified), `git mv` this plan into `docs/plans/implemented/`, same name and
   number, and add its row to that folder's README where there is one, in the same follow-up commit.

## Prompts — one per task

One session each; each block is complete on its own. Gates run locally. No prompt touches the lab, pushes
or deploys: H1 and H2 are the owner's.

| # | Stack | Agent | Depends on | Runs beside | Budget |
|---|---|---|---|---|---|
| H1 | `human` | **the owner** | none | T1, O1, G1 | ~10 min |
| T1 | `ts` | `tooling-engineer` | none | H1 | ~50k |
| O1 | `infra` | `devops-engineer` | T1 | H1 | ~75k |
| G1 | `ts` | `tooling-engineer` | T1, O1 | H1 | ~60k |
| H2 | `human` | **the owner** | H1, G1 | DOC1 | ~15 min |
| DOC1 | `docs` | `documenter` | G1 | H2 | ~70k |

T1, O1, G1 and DOC1 run one after another. H1 can be done at any time; H2 waits for H1 and G1. H1 and H2
have no block: their steps are in §5. T1, O1 and G1 have landed; one prompt is live.

---

### DOC1 — The guides and the delivery note (documenter, docs)

````
Depends on: G1
Agent: documenter · Stack: docs

You are `documenter`. Task DOC1 of docs/plans/052-hosted-mcp-with-a-token.md: the Identity & Access and
Connect AI guides say how each way of connecting works, and docs/deliveries/052-hosted-mcp-with-a-token.md
says what people can do now.

Read, in this order:
1. .claude/rules/product/business-model.md and .claude/rules/product/feature-docs.md.
2. The plan: the header, §2, §3, D2, D3, and every `As built` note.
3. docs/business-model/areas/identity-access.md, "Connect an AI assistant";
   docs/business-model/areas/connect-ai.md, "Connect an outside app".
4. The code, which is the evidence: packages/mcp/src/http.ts, deploy/shanks/Caddyfile (`mcp_off`,
   `mcp_on`), frontend/src/features/account/ConnectAssistantPage.tsx.
5. docs/deliveries/039-connect-ai.md, for the note's shape and the line this plan reverses.
6. The plan's "Close-out — every task".

Write:
- identity-access.md: connecting with a token works from any network; what a revoked or expired token
  looks like; a dropped session comes back by itself.
- connect-ai.md: the same address takes a pasted token, or a browser sign-in where AI is on.
- The delivery note, saying that it reverses 039's "The address outside apps use" line.

Traps:
- Leave 039's delivery note as it is.
- Do not call it live on the lab unless H1's `As built` note says so.
- T1 proved the server's `404`, not that a host then reconnects. Say a dropped session comes back by
  itself only if a later `As built` note records a host doing it; otherwise say the server asks for it.
- Screenshots never block this task: `**Screenshots:** pending`.

Gate: your doc lint over the documents you touched and over docs/deliveries.

Commit: `docs(connect-ai): connect with a token from any network (052 DOC1)`.
Deleting this block leaves none, so file the plan. If H1 or H2 is not done, say so in `Status:`.
Close out per the plan's "Close-out — every task" before you stop.
````
