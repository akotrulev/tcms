/**
 * S2 — `/account/ai`: the person's own model key (spec `## Experience`, AC1).
 *
 * The key is tested against its vendor before it is kept, and kept only in this browser. The test is a
 * plain call and not a mutation: a mutation's variables stay in the query client's cache.
 */
import { zodResolver } from '@hookform/resolvers/zod';
import { Controller, useForm, useWatch } from 'react-hook-form';
import { useLocation, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { useAssist } from '../../api/queries';
import type { AssistModel } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Checkbox, Input } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { describeGatewayError } from '../../lib/describeError';
import { MODEL_VENDOR_LABELS } from '../../lib/labels';
import { toast } from '../../notifications/toast';
import { testModelKey } from '../assistant/gatewayClient';
import { detectVendor, forgetModelKey, saveModelKey, useModelKey } from '../assistant/keyStore';
import { NotFoundPage } from '../NotFoundPage';

const TEST_ID = 'AiKey';

const schema = z.object({
  key: z
    .string()
    .trim()
    .min(1, 'Paste your key.')
    .refine((key) => detectVendor(key) !== null, 'This does not look like a key from Anthropic, OpenAI, Google or OpenRouter.'),
  model: z.string(),
  remember: z.boolean(),
});

type Values = z.infer<typeof schema>;

export function AiKeyPage() {
  const assist = useAssist();
  if (assist.data?.enabled === false) return <NotFoundPage />;

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title="AI key"
        subtitle="The assistant runs on your own model key. It stays in this browser and is never stored by the product."
      />
      <div className="flex max-w-[640px] flex-col gap-3.5">
        <DataRegion testId={`${TEST_ID}.Models`} state={{ ...assist, refetch: () => void assist.refetch() }}>
          {(status) => (
            <>
              <CurrentKey models={status.models} />
              <KeyForm models={status.models} />
            </>
          )}
        </DataRegion>
      </div>
    </div>
  );
}

function CurrentKey({ models }: { models: AssistModel[] }) {
  const userId = useCurrentUserId();
  const current = useModelKey();

  return (
    <Panel title="Current key" testId={`${TEST_ID}.Current`}>
      {current ? (
        <div className="flex flex-col items-start gap-2.5 text-[13px] text-ink-2">
          <p className="m-0">
            {MODEL_VENDOR_LABELS[current.provider]} ·{' '}
            {models.find((model) => model.id === current.model)?.label ?? current.model} · ends in{' '}
            <Identifier testId={`${TEST_ID}.Current.Hint`}>{current.key.slice(-4)}</Identifier>
          </p>
          <p className="m-0 text-ink-3">
            {current.remembered ? 'Kept on this device until you forget it.' : 'Kept until you close this tab.'}
          </p>
          <Button size="sm" variant="danger" onClick={() => forgetModelKey(userId)} data-testid={`${TEST_ID}.ForgetButton`}>
            Forget key
          </Button>
        </div>
      ) : (
        <p className="m-0 text-[13px] text-ink-3" data-testid={`${TEST_ID}.Current.None`}>
          No key in this browser.
        </p>
      )}
    </Panel>
  );
}

function KeyForm({ models }: { models: AssistModel[] }) {
  const userId = useCurrentUserId();
  const navigate = useNavigate();
  const from = (useLocation().state as { from?: string } | null)?.from;
  const {
    register,
    handleSubmit,
    control,
    setError,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { key: '', model: '', remember: false },
  });
  const vendor = detectVendor(useWatch({ control, name: 'key' }));
  const offered = models.filter((model) => model.provider === vendor);

  const save = handleSubmit(async (values) => {
    const provider = detectVendor(values.key);
    const own = models.filter((model) => model.provider === provider);
    const model = (own.find((candidate) => candidate.id === values.model) ?? own[0])?.id;
    if (!provider || !model) {
      setError('key', { message: 'This instance offers no model for that vendor.' });
      return;
    }
    try {
      await testModelKey({ key: values.key, model });
    } catch (error) {
      const problem = describeGatewayError(error);
      setError(problem.action === 'key' ? 'key' : 'root', { message: `${problem.title}. ${problem.body}` });
      return;
    }
    saveModelKey(userId, { key: values.key, provider, model, remembered: values.remember });
    reset();
    toast('Your key works and is saved in this browser.', { variant: 'success' });
    // They came from the panel: take them back to what they were asking about.
    if (from) void navigate(from, { state: { openAssistant: true } });
  });

  return (
    <Panel title="Add or replace" testId={`${TEST_ID}.Form`}>
      <form noValidate onSubmit={(event) => void save(event)} className="flex flex-col gap-3">
        <Field
          label="Key"
          htmlFor="ai-key"
          error={errors.key?.message}
          help={vendor ? `Recognised: ${MODEL_VENDOR_LABELS[vendor]}` : 'From Anthropic, OpenAI, Google or OpenRouter.'}
        >
          <Input
            id="ai-key"
            type="password"
            autoComplete="off"
            spellCheck={false}
            aria-invalid={errors.key ? true : undefined}
            data-testid={`${TEST_ID}.KeyInput`}
            {...register('key')}
          />
        </Field>
        <Field
          label="Model"
          htmlFor="ai-model"
          help={vendor && offered.length === 0 ? 'This instance offers no model for that vendor.' : undefined}
        >
          <NativeSelect id="ai-model" disabled={offered.length === 0} data-testid={`${TEST_ID}.ModelSelect`} {...register('model')}>
            {offered.length === 0 && <option value="">Paste a key first</option>}
            {offered.map((model) => (
              <option key={model.id} value={model.id}>
                {model.label}
              </option>
            ))}
          </NativeSelect>
        </Field>
        <label className="flex items-center gap-2 text-[13px] text-ink-2">
          <Controller
            control={control}
            name="remember"
            render={({ field }) => (
              <Checkbox
                checked={field.value}
                onCheckedChange={(checked) => field.onChange(checked === true)}
                data-testid={`${TEST_ID}.RememberCheckbox`}
              />
            )}
          />
          Remember on this device
        </label>
        {errors.root && (
          <Banner tone="bad" data-testid={`${TEST_ID}.Error`}>
            <span role="alert">{errors.root.message}</span>
          </Banner>
        )}
        <div>
          <Button
            type="submit"
            variant="primary"
            disabled={isSubmitting}
            aria-busy={isSubmitting}
            data-testid={`${TEST_ID}.SaveButton`}
          >
            {isSubmitting ? 'Testing…' : 'Test and save'}
          </Button>
        </div>
      </form>
    </Panel>
  );
}
