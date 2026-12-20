import { useEffect, useMemo, useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { useIssueApiToken, useProjects, useRoles } from '../../api/queries';
import type { IssuedApiToken } from '../../api/types';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import {
  Button,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Input,
  Tabs,
  TabsContent,
  TabsList,
  TabsTrigger,
} from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { HALF_FILLED_DATETIME, isHalfFilled } from '../../lib/dateInput';
import { describeError } from '../../lib/describeError';
import { mcpInstallCommand, mcpServerConfig } from '../../lib/clientSetup';
import { CopyBlock } from '../../components/CopyBlock';
import { CopyField } from '../../components/CopyField';

/**
 * Issuing an API token — **the only screen in this product that displays a credential**, and the
 * only one that has to be right about showing something exactly once.
 *
 * ## The reveal is a second step of this dialog, not a toast and not a row
 *
 * `POST /api-tokens` answers with the plaintext and nothing can ever answer with it again. So the
 * three places this obviously *could* go are all wrong:
 *
 *   - a **toast** dismisses itself, which for a value that cannot be recovered means the product
 *     destroys the thing it just made while the user is reading the form they filled in;
 *   - a **row in the list** would mean the secret entered the query cache — a store the whole app
 *     reads, kept alive by every other consumer of that key (`useIssueApiToken` says so too);
 *   - **closing on success** and mailing it later is the invitation flow's shape and there is no
 *     second delivery here.
 *
 * So the form is replaced in place by the secret, the dialog cannot be dismissed by accident from
 * that state, and its only exit is a button that says what it costs. The value lives in the
 * mutation's own `data` — memory belonging to this hook instance — and the dialog is mounted
 * conditionally by its opener, so closing it unmounts the component and the plaintext goes with
 * it. **Nothing persists it**: no cache write, no `localStorage`, no URL.
 *
 * ## The role filter is `scope !== 'SYSTEM'` and it is NOT `GrantRoleDialog`'s filter
 *
 * That dialog narrows to PROJECT-scope roles once a project is chosen, because a company-scope
 * grant pinned to one project is a contradiction. **A token is not a grant.** Pinning it to a
 * project is a hard *ceiling* on where the credential works, not a statement about the role's
 * scope, and the server refuses exactly two things — a SYSTEM-scope role, and the membership
 * baseline that never reaches the wire. Copying the neighbouring filter would hide roles the API
 * accepts, which is §62's unselectable-option defect arriving from the other side: an
 * administrator who cannot offer Company Admin to a project-pinned token has no way to learn the
 * product allows it.
 *
 * ## What the form does NOT ask
 *
 * There is no owner field, and its absence is a security property rather than a simplification:
 * the owner is the caller, a token's permissions are the role's **intersected** with the owner's
 * own, and a nominated owner would be a way to mint a credential more powerful than yourself by
 * naming somebody more powerful. The dialog states the intersection instead, because it is the
 * one thing an administrator cannot infer from the two selects — choosing "Company Admin" does
 * not necessarily produce a Company Admin token.
 */

/** `ApiTokenService.MAX_NAME`. Mirrored, not guessed — the server's message quotes the number. */
const MAX_NAME = 120;

/** The wide answer, distinct from an unset select. Not a uuid, so it cannot collide with one. */
const ALL_PROJECTS = 'ALL';

const TestId = 'Admin.TokenIssue';

type FieldName = 'name' | 'roleId' | 'expiresAt';

/**
 * `datetime-local` yields `2026-09-01T14:00` in the browser's zone; the contract wants an instant.
 * Converting through `Date` is what applies the offset — sending the literal string would post a
 * local wall-clock time as if it were UTC, so a token issued in Sofia would expire three hours
 * early and nothing on either side would say why.
 */
function toInstant(local: string): string {
  return new Date(local).toISOString();
}

export function IssueTokenDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const issue = useIssueApiToken();
  const roles = useRoles();
  const projects = useProjects();

  const [name, setName] = useState('');
  const [roleId, setRoleId] = useState('');
  const [projectId, setProjectId] = useState<string>(ALL_PROJECTS);
  const [expiresAt, setExpiresAt] = useState('');
  const [fieldErrors, setFieldErrors] = useState<Partial<Record<FieldName, string>>>({});
  const [formError, setFormError] = useState<string | undefined>();
  /*
    Held here rather than read from `issue.data` so the reveal cannot flicker away: a background
    refetch or a re-render that resets the mutation would take the credential off screen with no
    way to get it back. Once it is set, this component is the reveal.
  */
  const [issued, setIssued] = useState<IssuedApiToken | null>(null);

  const issuableRoles = useMemo(
    /*
      Every role the API accepts, and only those. See the header on why this is not the grant
      dialog's scope-dependent filter.

      DO NOT ADD `role.assignable` HERE. It is the filter the grant dialog and RoleReference both
      apply, and copying it into this one is the change that looks like consistency: Agent (V40) is
      `assignable = false` precisely because nobody is ever an Agent, and this form is the ONLY
      place in the product where it can be chosen. Adding the term makes the role unobtainable and
      nothing else on any screen changes.
    */
    () => (roles.data ?? []).filter((role) => role.scope !== 'SYSTEM'),
    [roles.data],
  );
  const selectedRole = issuableRoles.find((role) => role.id === roleId);
  const agentSelected = selectedRole?.name === 'Agent';

  /*
    The KEY of the project a pinned token is bound to, for `TCMS_PROJECT` in the local MCP shape.
    Resolved from the list this form already loaded, because the response carries the project's id
    and `TCMS_PROJECT` is matched on the key a person types (`packages/client/src/core/project.ts`).

    `undefined` covers both an unpinned token and a pinned one whose project the list has not
    answered for, and the config simply omits the line — which is correct rather than degraded: a
    token bound to one project resolves that project server-side from `GET /projects` anyway, and
    the variable exists for the token that can see several.
  */
  const issuedProjectKey = (projects.data ?? []).find(
    (project) => project.id === issued?.token.projectId,
  )?.key;

  /*
    The default the server's rule needs to be a nudge rather than an obstacle. `expiresAt` is
    required for an Agent token — it lives on somebody's machine, where the realistic end is that
    nobody ever revokes it — and a required date field with no default is a form that stops the
    person filling it in. Ninety days is a release cycle or two: long enough not to interrupt work,
    short enough that a forgotten credential dies.

    Keyed on the role NAME rather than an id, because ids are seeded data the client does not hold
    and this is affordance: `ApiTokenService` is what refuses a null expiry, so being wrong here
    costs a 400 rather than a credential that never expires.

    It only ever FILLS a blank field. Overwriting a date somebody typed — on a re-pick, or when
    they switch away and back — would silently replace a decision with a default.
  */
  useEffect(() => {
    if (!agentSelected || expiresAt) return;
    const ninetyDays = new Date(Date.now() + 90 * 24 * 60 * 60 * 1000);
    // `datetime-local` wants the browser's own wall clock, which is what `toInstant` converts back
    // out of on submit; an ISO string here would show the user a UTC time labelled as theirs.
    const pad = (value: number) => String(value).padStart(2, '0');
    setExpiresAt(
      `${ninetyDays.getFullYear()}-${pad(ninetyDays.getMonth() + 1)}-${pad(ninetyDays.getDate())}` +
        `T${pad(ninetyDays.getHours())}:${pad(ninetyDays.getMinutes())}`,
    );
  }, [agentSelected, expiresAt]);

  useEffect(() => {
    if (open && !issued) setFieldErrors({});
  }, [open, issued]);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setFieldErrors({});
    setFormError(undefined);
    if (isHalfFilled(event.currentTarget, 'token-expires')) {
      setFieldErrors({ expiresAt: HALF_FILLED_DATETIME });
      return;
    }
    try {
      setIssued(
        await issue.mutateAsync({
          name: name.trim(),
          roleId,
          projectId: projectId === ALL_PROJECTS ? null : projectId,
          // Absent and blank are the same intent here — "no expiry" — and the contract spells it
          // `null`. An empty string on a date-time field is a 400 nobody typed.
          expiresAt: expiresAt ? toInstant(expiresAt) : null,
        }),
      );
    } catch (error) {
      // The server keys `Problem.errors` by the input schema's field names, so each message lands
      // on the control that caused it. A 403 has no field and goes to the form-level alert through
      // `describeError`, the one place an error becomes user-facing copy.
      if (error instanceof ApiError && error.fieldErrors) {
        const landed: Partial<Record<FieldName, string>> = {};
        for (const [field, messages] of Object.entries(error.fieldErrors)) {
          if (field === 'name' || field === 'roleId' || field === 'expiresAt') {
            landed[field] = messages.join(' ');
          }
        }
        if (Object.keys(landed).length > 0) {
          setFieldErrors(landed);
          return;
        }
      }
      setFormError(describeError(error).body);
    }
  };

  if (issued) {
    /*
      The MCP configuration is offered for an `Agent` token and no other, because this is the only
      credential the surface is for: an Automation Service token belongs in a pipeline's secret
      store, and printing an agent config beside it would suggest a use it was not issued for. The
      name is matched rather than an id because ids are seeded data this client does not hold — the
      same reason `agentSelected` above does it.
    */
    const isAgent = issued.token.roleName === 'Agent';
    return (
      <Dialog open={open}>
        {/*
          No `onOpenChange`, and this is the one dialog in the app that refuses one. Esc and a
          click on the overlay are the two ways a person dismisses a dialog without meaning to,
          and here that destroys a value nothing can produce again. The Done button is the only
          exit and it says what pressing it costs.
        */}
        <DialogContent
          /*
            The agent reveal is the tallest thing this dialog renders — a warning, the secret, and
            a configuration block — and `DialogContent` is centred with no height of its own, so
            content taller than the viewport is clipped at both ends with nothing to scroll and the
            only exit button off screen. Capped and scrolled here rather than in the kit: every
            other dialog in the app fits, and giving all of them a scroll container would change
            their overlay behaviour for a problem they do not have.
          */
          className={isAgent ? 'max-h-[85vh] max-w-2xl overflow-y-auto' : 'max-w-lg'}
          onEscapeKeyDown={(event) => event.preventDefault()}
          onInteractOutside={(event) => event.preventDefault()}
          data-testid={`${TestId}.Secret`}
        >
          <DialogHeader>
            <DialogTitle>Copy the token for {issued.token.name}</DialogTitle>
          </DialogHeader>

          <div className="mt-4 flex flex-col gap-4">
            <div data-testid={`${TestId}.Secret.Warning`}>
              <Banner tone="warn">
                <span role="alert">
                  This is the only time this token is shown. Store it in your CI system's secret
                  store now — it cannot be recovered, and nothing here can show it again.
                </span>
              </Banner>
            </div>

            <CopyField
              label="Token"
              value={issued.secret}
              testId={`${TestId}.Secret.Value`}
              /*
                Rendered as text rather than a masked field. A reveal that hides what it just
                created makes the person paste blind into a secret store and gives them nothing to
                check against afterwards — and the `tokenPrefix` on the row below exists precisely
                so this value can be matched later. It is on screen because they asked for it.
              */
            />

            <p className="text-[12.5px] leading-[1.55] text-ink-3">
              The list will show its first 12 characters —{' '}
              <b className="font-medium text-ink">{issued.token.tokenPrefix}</b> — so you can tell
              which CI configuration this row belongs to. If you lose the token, revoke this one and
              issue another.
            </p>

            {isAgent && <AgentSetup issued={issued} projectKey={issuedProjectKey} />}
          </div>

          <DialogFooter>
            <Button variant="primary" onClick={onClose} data-testid={`${TestId}.Secret.Done`}>
              I've stored it — close
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    );
  }

  return (
    <Dialog open={open} onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-lg" data-testid={TestId}>
        <form onSubmit={(event) => void submit(event)} noValidate aria-busy={issue.isPending}>
          <DialogHeader>
            <DialogTitle>Issue an API token</DialogTitle>
          </DialogHeader>

          <div className="mt-4 flex flex-col gap-4">
            {formError && (
              <div data-testid={`${TestId}.Error`}>
                <Banner tone="bad">
                  <span role="alert">{formError}</span>
                </Banner>
              </div>
            )}

            <Field
              label="Name"
              htmlFor="token-name"
              error={fieldErrors.name}
              help='What this token is for — "Nightly regression, staging". You will read this when deciding which one to revoke.'
            >
              <Input
                id="token-name"
                required
                autoFocus
                maxLength={MAX_NAME}
                value={name}
                onChange={(event) => setName(event.target.value)}
                data-testid={`${TestId}.Name`}
              />
            </Field>

            <Field
              label="Role"
              htmlFor="token-role"
              error={fieldErrors.roleId}
              help={
                selectedRole?.description ??
                'The role the token carries — not your own. Automation Service is the one built for CI.'
              }
            >
              <NativeSelect
                id="token-role"
                required
                value={roleId}
                onChange={(event) => setRoleId(event.target.value)}
                data-testid={`${TestId}.Role`}
              >
                {issuableRoles.map((role) => (
                  <option key={role.id} value={role.id}>
                    {role.name}
                  </option>
                ))}
              </NativeSelect>
            </Field>

            <Field
              label="Where it works"
              htmlFor="token-project"
              help={
                projectId === ALL_PROJECTS
                  ? 'Every project you can reach, including ones created later.'
                  : 'A hard limit: the token is inert on every other project.'
              }
            >
              <NativeSelect
                id="token-project"
                value={projectId}
                onChange={(event) => setProjectId(event.target.value)}
                data-testid={`${TestId}.Project`}
              >
                <option value={ALL_PROJECTS}>Every project I can reach</option>
                {(projects.data ?? []).map((project) => (
                  <option key={project.id} value={project.id}>
                    {project.name}
                  </option>
                ))}
              </NativeSelect>
            </Field>

            <Field
              label="Expires"
              htmlFor="token-expires"
              error={fieldErrors.expiresAt}
              help={
                agentSelected
                  ? 'Required for an agent token, and pre-filled with 90 days. It lives on a machine somebody uses rather than in a pipeline, so it has to have an end.'
                  : /*
                      Empty is the default and the copy says so rather than leaving a blank field
                      reading as one somebody forgot. §116 made expiry optional deliberately: a
                      credential that dies mid-release without anybody deciding to withdraw it is
                      an outage, and the withdrawal that IS a decision is Revoke.
                    */
                    'Optional. Leave it empty and the token lasts until it is revoked.'
              }
            >
              <Input
                id="token-expires"
                type="datetime-local"
                required={agentSelected}
                value={expiresAt}
                onChange={(event) => setExpiresAt(event.target.value)}
                data-testid={`${TestId}.Expires`}
              />
            </Field>

            {/*
              Said before the token exists rather than discovered when a pipeline 403s. The
              intersection is the one rule an administrator cannot see from the selects above —
              picking a powerful role does not produce a powerful token if the issuer's own grants
              do not reach that far.
            */}
            <div data-testid={`${TestId}.Hint`}>
              <Banner tone="neutral">
                <span>
                  The token can do what this role allows <em>and</em> what you can already do —
                  whichever is narrower. It never exceeds your own access, and it shrinks if yours
                  does.
                </span>
              </Banner>
            </div>
          </div>

          <DialogFooter>
            <Button variant="quiet" onClick={onClose} data-testid={`${TestId}.Cancel`}>
              Cancel
            </Button>
            <Button
              type="submit"
              variant="primary"
              disabled={issue.isPending || !name.trim() || !roleId}
              data-testid={`${TestId}.Submit`}
            >
              {issue.isPending ? 'Issuing…' : 'Issue token'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

/**
 * The finished MCP configuration, with the token already in it — the reason this dialog is the
 * fastest way to connect an agent.
 *
 * ## Why the secret is rendered a second time, in a second shape
 *
 * Everything above about the reveal applies unchanged: this is the same value on the same screen,
 * in the same component that is unmounted when the dialog closes, and nothing persists it — no
 * cache write, no `localStorage`, no URL. What it adds is the part a user would otherwise do by
 * hand, badly: read the instance's own address, know that the hosted endpoint hangs off it at
 * `/mcp`, and paste a 64-character secret into a JSON file without losing a character. A guide
 * that says "replace &lt;your token&gt;" is three chances to get it wrong at the one moment the
 * value cannot be looked up again.
 *
 * The blocks come from `lib/clientSetup.ts`, which the help page renders from too — so the shape
 * an administrator copies here and the shape the guide documents cannot disagree.
 *
 * **Hosted is the default tab and may not be switched on.** The endpoint is behind a compose
 * profile (`docs/specs/client-distribution.md`), which is the operator's decision and not
 * something this screen can see; the local tab needs nothing from them, so the note names both
 * rather than guessing which one this instance can serve.
 */
function AgentSetup({
  issued,
  projectKey,
}: {
  issued: IssuedApiToken;
  projectKey: string | undefined;
}) {
  const origin = window.location.origin;
  const token = issued.secret;

  return (
    <div className="border-t border-line pt-4" data-testid={`${TestId}.Secret.Mcp`}>
      <h3 className="mb-1 text-[14px] font-semibold text-ink">Connect your agent</h3>
      <p className="mb-3 text-[12.5px] leading-[1.55] text-ink-3">
        The configuration for your MCP host, with this token already in it. Copy one of these
        instead of the token above — it carries the secret, so paste it where a credential belongs.
      </p>

      <Tabs defaultValue="hosted">
        <TabsList className="mb-3">
          <TabsTrigger value="hosted" data-testid={`${TestId}.Secret.Mcp.Tab.Hosted`}>
            Hosted — nothing to install
          </TabsTrigger>
          <TabsTrigger value="stdio" data-testid={`${TestId}.Secret.Mcp.Tab.Stdio`}>
            Local, over stdio
          </TabsTrigger>
        </TabsList>

        <TabsContent value="hosted">
          <CopyBlock
            label="MCP configuration"
            value={mcpServerConfig({ transport: 'hosted', origin, token })}
            testId={`${TestId}.Secret.Mcp.Hosted`}
          />
        </TabsContent>

        <TabsContent value="stdio">
          <CopyBlock
            label="Install"
            value={mcpInstallCommand(origin)}
            testId={`${TestId}.Secret.Mcp.Install`}
          />
          <CopyBlock
            label="MCP configuration"
            value={mcpServerConfig({ transport: 'stdio', origin, token, project: projectKey })}
            testId={`${TestId}.Secret.Mcp.Stdio`}
          />
        </TabsContent>
      </Tabs>

      <p className="text-[12.5px] leading-[1.55] text-ink-3">
        Hosted needs the endpoint switched on for this instance; local needs the server installed
        from the line above. What each tool can do, and what an agent deliberately cannot, is in{' '}
        <RouterLink to="/help/mcp" className="text-steel no-underline hover:underline">
          Help → AI agent access
        </RouterLink>
        .
      </p>
    </div>
  );
}
