import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import { App } from './App';
import { mockApi, ok, DHAKA } from './test/utils';

afterEach(() => vi.unstubAllGlobals());

function renderAt(route: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[route]}><App /></MemoryRouter>
    </QueryClientProvider>,
  );
}

describe('App shell', () => {
  it('redirects / to the students page and shows title, nav and branch dropdown', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /students': ok([]) });
    renderAt('/');
    expect(await screen.findByRole('heading', { name: /student তালিকা/i })).toBeInTheDocument();
    expect(screen.getByText(/student fee & due ledger/i)).toBeInTheDocument();
    for (const name of [/^setup$/i, /ভর্তি/, /^students$/i, /দৈনিক collection/, /due report/i]) {
      expect(screen.getByRole('link', { name })).toBeInTheDocument();
    }
    expect(await screen.findByLabelText(/branch/i)).toBeInTheDocument();
  });

  it('shows a not-found message for unknown routes', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]) });
    renderAt('/nope');
    expect(await screen.findByText(/page not found/i)).toBeInTheDocument();
  });

  it.each([
    ['/setup', /^setup$/i],
    ['/admission', /ভর্তি \(admission\)/i],
    ['/collections', /দৈনিক collection/],
    ['/dues', /due report/i],
  ])('renders %s', async (route, heading) => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /programs': ok([]) });
    renderAt(route);
    expect(await screen.findByRole('heading', { level: 1, name: heading })).toBeInTheDocument();
  });
});
