/**
 * S3 — `/projects/:projectId/settings/server-agent`: the project's own AI for work nobody is at the
 * keyboard for (spec `## Experience`, AC8–AC10, AC15, AC17). Managers only.
 *
 * The key is write-only: the field is always empty when it loads, and saving is a plain call rather
 * than a mutation, whose variables would stay in the query client's cache.
 */
import { zodResolver } from '@hookform/resolvers/zod';
import { useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Controller, useForm, useWatch } from 'react-hook-form';
import { Link as RouterLink, useParams } from 'react-router-dom';
import { z } from 'zod';
import { ApiError, TIMEOUTS, api } from '../../api/client';
import { keys, useAiJob, useAssist, useMyPermissions, useProject, useServerAgent } from '../../api/queries';
import type { AiJob, AssistModel, ServerAgent, ServerAgentInput } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Badge, Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Input, Skeleton, Switch } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { describeError } from '../../lib/describeError';
import { formatCount } from '../../lib/format';
import { AI_JOB_STATE_LABELS, AI_JOB_WAITING_LABELS, MODEL_VENDOR_LABELS } from '../../lib/labels';
import { toast } from '../../notifications/toast';
import { NotFoundPage } from '../NotFoundPage';
import { SettingsSubnav } from './SettingsSubnav';

const TEST_ID = 'ServerAgent';

/** The contract's limits (`ServerAgentInput`). */
const MIN_BUDGET = 1_000;
const MAX_BUDGET = 1_000_000_000;
const DEFAULT_BUDGET = 2_000_000;
const MIN_KEY = 8;
const MAX_KEY = 500;

export function ServerAgentPage() {
  const { projectId = '' } = useParams();
  const assist = useAssist();
  if (assist.data?.enabled === false) return <NotFoundPage />;

  return (
    <div>
      <PageHeader
        views={<SettingsSubnav projectId={projectId} />}
        testId={`${TEST_ID}.Header`}
        title="Server agent"
        documentTitle="Server agent"
        subtitle="Runs this project’s AI work when nobody is at the keyboard, on the project’s own key."
      />
      <div className="flex max-w-[640px] flex-col gap-3.5">
        <DataRegion testId={`${TEST_ID}.Models`} state={{ ...assist, refetch: () => void assist.refetch() }}>
          {(status) => <ForManagers projectId={projectId} models={status.models} />}
        </DataRegion>
      </div>
    </div>
  );
}

function ForManagers({ projectId, models }: { projectId: string; models: AssistModel[] }) {
  const permissions = useMyPermissions(projectId);
  const gate = useCan(projectId);
  const agent = useServerAgent(projectId);
  const project = useProject(projectId);

  if (permissions.isPending) return <Skeleton className="h-40 rounded-sm" />;
  if (!gate.can('project:settings')) {
    return (
      <Banner tone="warn" data-testid={`${TEST_ID}.Forbidden`}>
        <span>
          Only a Manager of {project.data?.name ?? 'this project'} can set up its server agent. Whether it is working
          shows on <RouterLink to={`/projects/${projectId}/ai`}>AI work</RouterLink>.
        </span>
      </Banner>
    );
  }

  return (
    <DataRegion testId={`${TEST_ID}.Region`} state={{ ...agent, refetch: () => void agent.refetch() }}>
      {(data) => <Settings projectId={projectId} agent={data} models={models} />}
    </DataRegion>
  );
}

function Settings({ projectId, agent, models }: { projectId: string; agent: ServerAgent; models: AssistModel[] }) {
  return (
    <div className="flex flex-col gap-3.5">
      <State agent={agent} />
      {/* Remounted by a save or a removal, not by the check beside it. */}
      <AgentForm key={agent.configured ? (agent.updatedAt ?? 'set') : 'new'} projectId={projectId} agent={agent} models={models} />
      <Actions projectId={projectId} agent={agent} />
    </div>
  );
}

function State({ agent }: { agent: ServerAgent }) {
  const used = agent.tokensThisMonth;
  const budget = agent.monthlyTokenBudget;
  const spent = used >= budget;
  const share = Math.min(100, Math.round((used / budget) * 100));

  return (
    <Panel title="State" testId={`${TEST_ID}.State`}>
      <div className="flex flex-col gap-2.5 text-[13px] text-ink-2">
        <div>
          {!agent.configured ? (
            <Badge tone="plain">Not set up</Badge>
          ) : agent.keyRefusedCode ? (
            <Badge tone="failed">Key refused</Badge>
          ) : agent.enabled ? (
            <Badge tone="passed">On</Badge>
          ) : (
            <Badge tone="plain">Off</Badge>
          )}
        </div>
        {agent.keyRefusedCode && (
          <Banner tone="bad" data-testid={`${TEST_ID}.KeyRefused`}>
            <span role="alert">
              The vendor refused this key ({agent.keyRefusedCode}). Work is waiting: save a new key.
            </span>
          </Banner>
        )}
        {agent.configured && (
          <>
            <p className="m-0" data-testid={`${TEST_ID}.Usage`}>
              {formatCount(used)} of {formatCount(budget)} tokens used this month
              {spent && ' — the budget is spent, so no new work starts'}
            </p>
            <div
              role="progressbar"
              aria-label="This month’s tokens against the budget"
              aria-valuemin={0}
              aria-valuemax={100}
              aria-valuenow={share}
              data-testid={`${TEST_ID}.UsageBar`}
              className="h-1.5 overflow-hidden rounded-full bg-wash-3"
            >
              <div className={spent ? 'h-full bg-[color:var(--color-failed)]' : 'h-full bg-steel'} style={{ width: `${share}%` }} />
            </div>
          </>
        )}
      </div>
    </Panel>
  );
}

const value = (model: Pick<AssistModel, 'provider' | 'id'>) => `${model.provider}:${model.id}`;

const schema = (agent: ServerAgent) =>
  z
    .object({
      model: z.string().min(1, 'Pick a model.'),
      apiKey: z.string().trim(),
      enabled: z.boolean(),
      dailyDigest: z.boolean(),
      budget: z
        .string()
        .trim()
        .regex(/^\d+$/, 'Enter a whole number of tokens.')
        .refine((v) => Number(v) >= MIN_BUDGET, `At least ${formatCount(MIN_BUDGET)} tokens.`)
        .refine((v) => Number(v) <= MAX_BUDGET, `At most ${formatCount(MAX_BUDGET)} tokens.`),
    })
    .superRefine((values, context) => {
      const issue = (message: string) => context.addIssue({ code: z.ZodIssueCode.custom, path: ['apiKey'], message });
      const provider = values.model.split(':')[0];
      if (!values.apiKey) {
        if (!agent.configured) issue('Paste a key.');
        else if (provider !== agent.provider) issue('A different vendor needs its own key.');
      } else if (values.apiKey.length < MIN_KEY || values.apiKey.length > MAX_KEY) {
        issue(`A key is ${MIN_KEY} to ${MAX_KEY} characters.`);
      }
    });

type Values = z.infer<ReturnType<typeof schema>>;

function AgentForm({ projectId, agent, models }: { projectId: string; agent: ServerAgent; models: AssistModel[] }) {
  const client = useQueryClient();
  const saved = models.find((m) => m.provider === agent.provider && m.id === agent.model);
  const {
    register,
    handleSubmit,
    control,
    setError,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<Values>({
    resolver: zodResolver(schema(agent)),
    defaultValues: {
      model: saved ? value(saved) : models[0] ? value(models[0]) : '',
      apiKey: '',
      enabled: agent.configured ? agent.enabled : true,
      dailyDigest: agent.dailyDigest,
      budget: String(agent.configured ? agent.monthlyTokenBudget : DEFAULT_BUDGET),
    },
  });
  const typedKey = useWatch({ control, name: 'apiKey' });
  const vendors = [...new Set(models.map((m) => m.provider))];

  const save = handleSubmit(async (values) => {
    const separator = values.model.indexOf(':');
    const body: ServerAgentInput = {
      provider: values.model.slice(0, separator) as ServerAgentInput['provider'],
      model: values.model.slice(separator + 1),
      ...(values.apiKey ? { apiKey: values.apiKey } : {}),
      enabled: values.enabled,
      monthlyTokenBudget: Number(values.budget),
      dailyDigest: values.dailyDigest,
    };
    try {
      const next = await api.put<ServerAgent>(`/projects/${encodeURIComponent(projectId)}/server-agent`, body, {
        timeoutMs: TIMEOUTS.interactive,
      });
      reset({ ...values, apiKey: '' });
      client.setQueryData(keys.serverAgent(projectId), next);
      void client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });
      toast('Server agent saved.', { variant: 'success' });
    } catch (error) {
      const fields = error instanceof ApiError ? error.fieldErrors : null;
      const named = (
        [
          ['model', 'model'],
          ['apiKey', 'apiKey'],
          ['monthlyTokenBudget', 'budget'],
        ] as const
      ).filter(([wire]) => fields?.[wire]);
      named.forEach(([wire, field]) => setError(field, { message: fields?.[wire]?.join(' ') }));
      if (named.length === 0) setError('root', { message: describeError(error).body });
    }
  });

  return (
    <Panel title={agent.configured ? 'Settings' : 'Set it up'} testId={`${TEST_ID}.Form`}>
      <form noValidate onSubmit={(event) => void save(event)} className="flex flex-col gap-3">
        <Field label="Model" htmlFor="agent-model" error={errors.model?.message}>
          <NativeSelect id="agent-model" data-testid={`${TEST_ID}.ModelSelect`} {...register('model')}>
            {vendors.map((vendor) => (
              <optgroup key={vendor} label={MODEL_VENDOR_LABELS[vendor]}>
                {models
                  .filter((m) => m.provider === vendor)
                  .map((m) => (
                    <option key={value(m)} value={value(m)}>
                      {m.label}
                    </option>
                  ))}
              </optgroup>
            ))}
          </NativeSelect>
        </Field>
        <Field
          label="Key"
          htmlFor="agent-key"
          error={errors.apiKey?.message}
          help={
            agent.keyHint
              ? `The saved key ends in ${agent.keyHint}. Leave this empty to keep it.`
              : 'Saved encrypted and never shown again.'
          }
        >
          <Input
            id="agent-key"
            type="password"
            autoComplete="off"
            spellCheck={false}
            aria-invalid={errors.apiKey ? true : undefined}
            data-testid={`${TEST_ID}.KeyInput`}
            {...register('apiKey')}
          />
        </Field>
        <Field label="Monthly token budget" htmlFor="agent-budget" error={errors.budget?.message}>
          <Input
            id="agent-budget"
            inputMode="numeric"
            aria-invalid={errors.budget ? true : undefined}
            data-testid={`${TEST_ID}.BudgetInput`}
            {...register('budget')}
          />
        </Field>
        <label className="flex items-center gap-2 text-[13px] text-ink-2">
          <Controller
            control={control}
            name="enabled"
            render={({ field }) => (
              <Switch checked={field.value} onCheckedChange={field.onChange} data-testid={`${TEST_ID}.EnabledSwitch`} />
            )}
          />
          Switched on
        </label>
        <div className="flex flex-col gap-1">
          <label className="flex items-center gap-2 text-[13px] text-ink-2">
            <Controller
              control={control}
              name="dailyDigest"
              render={({ field }) => (
                <Switch
                  checked={field.value}
                  onCheckedChange={field.onChange}
                  aria-describedby="agent-digest-help"
                  data-testid={`${TEST_ID}.DailyDigestSwitch`}
                />
              )}
            />
            Daily digest
          </label>
          <p id="agent-digest-help" className="m-0 text-[12px] text-ink-3">
            Each day with changes, writes a short summary of them for Activity, on this key.
          </p>
        </div>
        {errors.root && (
          <Banner tone="bad" data-testid={`${TEST_ID}.Error`}>
            <span role="alert">{errors.root.message}</span>
          </Banner>
        )}
        <div>
          <Button
            type="submit"
            variant="primary"
            disabled={isSubmitting || (!agent.configured && !typedKey)}
            aria-busy={isSubmitting}
            data-testid={`${TEST_ID}.SaveButton`}
          >
            {isSubmitting ? 'Saving…' : 'Save'}
          </Button>
        </div>
      </form>
    </Panel>
  );
}

/** Check and Remove: both act on what is saved, so both wait until something is. */
function Actions({ projectId, agent }: { projectId: string; agent: ServerAgent }) {
  const client = useQueryClient();
  const [jobId, setJobId] = useState<string>();
  const [checking, setChecking] = useState(false);
  const [checkFailure, setCheckFailure] = useState<string>();
  const [confirming, setConfirming] = useState(false);
  const [removing, setRemoving] = useState(false);
  const [removeFailure, setRemoveFailure] = useState<string>();
  const job = useAiJob(projectId, jobId);
  const state = job.data?.state;
  const settled = state !== undefined && state !== 'QUEUED' && state !== 'RUNNING';

  // The run may have marked the key, and has spent tokens: read the settings again.
  useEffect(() => {
    if (settled) void client.invalidateQueries({ queryKey: keys.serverAgent(projectId) });
  }, [settled, client, projectId]);

  const path = `/projects/${encodeURIComponent(projectId)}/server-agent`;

  const check = async () => {
    setChecking(true);
    setCheckFailure(undefined);
    try {
      const queued = await api.post<AiJob>(`${path}/check`, undefined, { timeoutMs: TIMEOUTS.interactive });
      client.setQueryData(keys.aiJob(projectId, queued.id), queued);
      setJobId(queued.id);
      void client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });
    } catch (error) {
      setCheckFailure(describeError(error).body);
    } finally {
      setChecking(false);
    }
  };

  const remove = async () => {
    setRemoving(true);
    setRemoveFailure(undefined);
    try {
      await api.del<void>(path, { timeoutMs: TIMEOUTS.interactive });
      setConfirming(false);
      setJobId(undefined);
      await client.invalidateQueries({ queryKey: keys.serverAgent(projectId) });
      void client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });
    } catch (error) {
      setRemoveFailure(describeError(error).body);
    } finally {
      setRemoving(false);
    }
  };

  return (
    <Panel title="Check and remove" testId={`${TEST_ID}.Actions`}>
      <div className="flex flex-col items-start gap-2.5">
        <p className="m-0 text-[12.5px] text-ink-3">
          A check asks the saved model to name this project, using the project’s key.
        </p>
        <div className="flex flex-wrap gap-2">
          <Button disabled={!agent.configured || checking} onClick={() => void check()} data-testid={`${TEST_ID}.CheckButton`}>
            Check
          </Button>
          <Button
            variant="danger"
            disabled={!agent.configured}
            onClick={() => setConfirming(true)}
            data-testid={`${TEST_ID}.RemoveButton`}
          >
            Remove
          </Button>
        </div>
        {checkFailure && (
          <Banner tone="bad" data-testid={`${TEST_ID}.CheckFailed`}>
            <span role="alert">{checkFailure}</span>
          </Banner>
        )}
        {job.data && <CheckResult job={job.data} />}
      </div>
      <ConfirmDialog
        open={confirming}
        title="Remove the server agent?"
        body="Its key and settings are deleted. Waiting work stays listed until someone runs it or a new agent is set up."
        confirmLabel="Remove"
        busy={removing}
        failure={removeFailure}
        onConfirm={() => void remove()}
        onClose={() => setConfirming(false)}
        testId={`${TEST_ID}.Confirm`}
      />
    </Panel>
  );
}

function CheckResult({ job }: { job: AiJob }) {
  return (
    <div role="status" className="w-full rounded-lg border border-line p-3 text-[13px] text-ink-2" data-testid={`${TEST_ID}.CheckResult`}>
      <p className="m-0 font-semibold text-ink">
        {AI_JOB_STATE_LABELS[job.state]}
        {job.waitingReason && ` — ${AI_JOB_WAITING_LABELS[job.waitingReason]}`}
      </p>
      {job.model && (
        <p className="m-0 mt-1">
          {job.model} · {formatCount(job.inputTokens + job.outputTokens)} tokens
        </p>
      )}
      {job.errorCode && <p className="m-0 mt-1">Failed with: {job.errorCode}</p>}
      {job.summary && <p className="m-0 mt-1">{job.summary}</p>}
    </div>
  );
}
