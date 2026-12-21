import { CopyField } from '../../components/CopyField';
import { Identifier } from '../../components/Identifier';
import { Banner } from '../../components/kit';
import {
  Button,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '../../components/ui';
import { useReturnFocus } from './useReturnFocus';

const TEST_ID = 'GitHubSetup';

/**
 * What a person pastes into GitHub's webhook form (plan 038 S1).
 *
 * `secret` is the result of the one write that serves it, held by the caller for as long as this
 * dialog is open and by nothing else. With one, the dialog is the only place that secret will ever
 * be shown, so Escape and a click outside are refused, as the CI credential's are, and the single
 * way out is **Done**. Without one (the row's "Setup details") the address is shown again and the
 * secret is not: the product keeps it sealed and cannot read it back, and the way to a new one is
 * "New secret".
 */
export function GitHubSetupDialog({
  repositoryName,
  hookUrl,
  secret,
  onClose,
}: {
  repositoryName: string;
  hookUrl: string;
  secret: string | null;
  onClose: () => void;
}) {
  const returnFocus = useReturnFocus();
  const showingSecret = secret !== null;
  const refuseDismissal = (event: Event) => {
    if (showingSecret) event.preventDefault();
  };

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && !showingSecret && onClose()}>
      <DialogContent
        className="max-w-lg"
        onCloseAutoFocus={returnFocus}
        onEscapeKeyDown={refuseDismissal}
        onInteractOutside={refuseDismissal}
        data-testid={`${TEST_ID}.Dialog`}
      >
        <DialogHeader>
          <DialogTitle>Connect {repositoryName} to GitHub</DialogTitle>
        </DialogHeader>

        <div className="mt-4 flex flex-col gap-4">
          <p className="m-0 text-[13px] leading-[1.55] text-ink-2">
            In GitHub, open the repository&rsquo;s <strong>Settings → Webhooks → Add webhook</strong> and
            enter these four things. Pull requests that name an issue key then follow the card.
          </p>

          <CopyField label="Payload URL" value={hookUrl} testId={`${TEST_ID}.Address`} />

          {showingSecret ?
            <section data-testid={`${TEST_ID}.Secret`} className="flex flex-col gap-2">
              <Banner tone="warn">
                <span role="alert">
                  This is the only time the secret is shown. Paste it into GitHub now — it cannot be
                  shown again. A lost one is replaced with <strong>New secret</strong>.
                </span>
              </Banner>
              <CopyField label="Secret" value={secret} testId={`${TEST_ID}.Secret`} />
            </section>
          : <p className="m-0 text-[12.5px] leading-[1.55] text-ink-3" data-testid={`${TEST_ID}.NoSecret`}>
              The secret is not shown again. If it was lost, choose <strong>New secret</strong>; the old
              one stops working.
            </p>
          }

          <dl className="m-0 grid grid-cols-[minmax(0,8rem)_minmax(0,1fr)] gap-x-3 gap-y-1.5 text-[12.5px]">
            <dt className="font-mono text-[11px] tracking-[.06em] text-ink-4 uppercase">Content type</dt>
            <dd className="m-0">
              <Identifier variant="muted">application/json</Identifier>
            </dd>
            <dt className="font-mono text-[11px] tracking-[.06em] text-ink-4 uppercase">Events</dt>
            <dd className="m-0 text-ink-2">Only <strong>Pull requests</strong>.</dd>
          </dl>
        </div>

        <DialogFooter>
          <Button variant="primary" onClick={onClose} data-testid={`${TEST_ID}.Done`}>
            Done
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
