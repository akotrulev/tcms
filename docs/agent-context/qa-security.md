# qa-security — orientation cache

Baseline: 3d1e073d plus S1's uncommitted work (2026-12-22). A lead, not evidence. No finding and no
authorization is cached here.

## Gates wired
- No SAST, secrets, SCA, DAST, fuzzing, container or TLS gate in `.github/workflows/` was checked for in S1: not mapped.
- Access control: `backend/tests/Tcms.IntegrationTests/` (NUnit, Testcontainers); AI credentials in `Acceptance/Assist/`,
  token reach in `Acceptance/TwoRoles/` and `Identity/MeAssistantsTests.cs`.
- Database role: `Schema/GatewayRoleTests.cs`, `Schema/SchemaConventionTests.cs`.
- Edge: `packages/gateway/src/edge.test.ts` (text of `deploy/shanks/Caddyfile`).
- Reviews: `docs/security/039-custody-review.md` (OWASP ids per finding; its "Not covered").

## Running
- One integration run needs Docker; the `.Acceptance.|.Identity.|.Schema.` slice takes over 10 minutes.
- Edge by hand: `caddy:2.11.4` with the Caddyfile, a self-signed pair at `/etc/caddy/tls/`, stubs on 8080 and 8787 in its
  network namespace, `curl --haproxy-protocol --path-as-is`.
- Identities: `AssistTest` (`World.Mara` Manager; session, assistant token, CI, in-app, server agent).
