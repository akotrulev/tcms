import { act, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Toaster } from '../components/ui';
import { toast } from './toast';

/**
 * Design language §7: *"success may auto-dismiss on 3–5 s; **a failure never does**"*.
 *
 * This is the rule no type can carry. On the superseded surface the timer came from the provider
 * and the `variant` came from the call site, so nothing connected the two — a page could raise
 * `variant: 'error'` onto a four-second auto-hide and every gate would stay green. `toast.ts`'s
 * mapping is now the only thing that sets a duration, and this says so out loud.
 *
 * Thirty seconds of fake time is well past any plausible auto-dismiss *and* past sonner's exit
 * animation, so a toast still in the DOM after it is one with no timer at all rather than a slow
 * one. `shouldAdvanceTime` is on because sonner renders a toast a tick after it is raised, and a
 * frozen clock never reaches that tick.
 */
describe('the transient notification surface', () => {
  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('does not auto-dismiss a failure', async () => {
    render(<Toaster />);
    toast("Couldn't record the result. Check your connection and try again.", { variant: 'error' });

    expect(await screen.findByTestId('Toast.Error')).toBeInTheDocument();

    act(() => {
      vi.advanceTimersByTime(30_000);
    });

    expect(screen.getByTestId('Toast.Error')).toBeInTheDocument();
  });

  it('auto-dismisses a success', async () => {
    render(<Toaster />);
    toast('Created TC-194', { variant: 'success' });

    expect(await screen.findByTestId('Toast.success')).toBeInTheDocument();

    act(() => {
      vi.advanceTimersByTime(30_000);
    });

    expect(screen.queryByTestId('Toast.success')).not.toBeInTheDocument();
  });

  /* jsdom lays nothing out, so this is the condition and not the position (051). */
  it("sits above the phone's bottom bar wherever one is drawn", async () => {
    render(<Toaster />);
    toast('Created TC-194', { variant: 'success' });

    await screen.findByTestId('Toast.success');

    expect(screen.getByRole('list')).toHaveClass(
      'max-sm:[body:has([data-bottom-bar])_&]:[--mobile-offset-bottom:calc(3.5rem+9px+env(safe-area-inset-bottom))]!',
    );
  });
});

/* Outside the fake clock above: a fourth toast raised under it after those three is never drawn. */
describe('the transient notification surface in the bare shell', () => {
  it("sits above the runner's fixed result bar, at whatever height that publishes", async () => {
    render(<Toaster />);
    toast('Recorded Passed for TC-3', { variant: 'success' });

    await screen.findByTestId('Toast.success');

    expect(screen.getByRole('list')).toHaveClass(
      'max-sm:[body:has([data-result-bar])_&]:[--mobile-offset-bottom:calc(var(--result-bar-height,16rem)+9px)]!',
    );
  });
});
