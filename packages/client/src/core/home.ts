/**
 * Home over both adapters — plan 049 T1: the one thing they must not spell twice.
 */
import type { components } from '../schema.js';

/** The periods `GET /home/activity` takes. It answers `7d` when none is named. */
export const HOME_PERIODS = ['1d', '7d', '30d'] as const satisfies readonly components['schemas']['HomePeriod'][];

export type HomePeriod = (typeof HOME_PERIODS)[number];
