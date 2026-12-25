import { render } from '@testing-library/react';
import { createElement, type ComponentProps, type ReactNode } from 'react';
import { createTestQueryClient } from '../../test/queryClient';
import { TestProviders } from '../../test/TestProviders';

/** A panel of the analytics screen inside the router and a query client. */
export function renderPanel(node: ReactNode) {
  const client = createTestQueryClient();
  const props = { client, userId: 'u1', route: '/projects/p1/analytics' } as ComponentProps<
    typeof TestProviders
  >;
  return { client, ...render(createElement(TestProviders, props, node)) };
}
