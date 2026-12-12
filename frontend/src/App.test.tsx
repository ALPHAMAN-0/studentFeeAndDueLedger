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
    expect(await screen.findByRole('heading', { level: 1, name: /^students$/i })).toBeInTheDocument();
    expect(screen.getByText(/student fee & due ledger/i)).toBeInTheDocument();
    for (const name of [/^setup$/i, /^admission$/i, /^students$/i, /^daily collection$/i, /^due report$/i]) {
      expect(screen.getByRole('link', { name })).toBeInTheDocument();
    }
    expect(await screen.findByLabelText(/branch/i)).toBeInTheDocument();
  });

  it('shows only English text: no Bangla words in the menu or on the pages', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /students': ok([]), 'GET /programs': ok([]) });
    // The taka sign (U+09F3) is a currency symbol, not a word, so it is allowed.
    const bangla = /[\u0980-\u09F2\u09F4-\u09FF]/;
    for (const route of ['/students', '/setup', '/admission', '/collections', '/dues']) {
      const { unmount } = renderAt(route);
      await screen.findByRole('heading', { level: 1 });
      expect(document.body.textContent).not.toMatch(bangla);
      unmount();
    }
  });

  it('shows a not-found message for unknown routes', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]) });
    renderAt('/nope');
    expect(await screen.findByRole('heading', { level: 1, name: /page not found/i })).toBeInTheDocument();
  });

  it('names the browser tab after the page, so screen readers hear which page opened', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /programs': ok([]) });
    renderAt('/dues');
    await screen.findByRole('heading', { level: 1, name: /due report/i });
    expect(document.title).toBe('Due report - Student Fee & Due Ledger');
  });

  it.each([
    ['/setup', /^setup$/i],
    ['/admission', /^admission$/i],
    ['/students', /^students$/i],
    ['/collections', /^daily collection$/i],
    ['/dues', /due report/i],
  ])('renders %s', async (route, heading) => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /programs': ok([]), 'GET /students': ok([]) });
    renderAt(route);
    expect(await screen.findByRole('heading', { level: 1, name: heading })).toBeInTheDocument();
  });
});
