import { type ReactElement } from 'react';
import { render } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { vi } from 'vitest';
import { BranchProvider } from '../branch/BranchContext';

export interface RecordedCall { method: string; path: string; search: string; body: any; headers: Record<string, string> }
export interface MockResponse { status?: number; body?: unknown }
export type Handler = MockResponse | ((call: RecordedCall) => MockResponse | Promise<MockResponse>);

export const ok = (body: unknown, status = 200): MockResponse => ({ status, body });
export const problem = (
  status: number, detail: string, code: string, errors?: Record<string, string[]>,
): MockResponse => ({ status, body: { status, title: 'x', detail, code, errors } });

/** Stubs global fetch. Keys look like "GET /branches" (path only, no query). */
export function mockApi(handlers: Record<string, Handler>) {
  const calls: RecordedCall[] = [];
  const fn = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = new URL(String(input));
    const method = init?.method ?? 'GET';
    const call: RecordedCall = {
      method,
      path: url.pathname,
      search: url.search,
      body: init?.body ? JSON.parse(String(init.body)) : undefined,
      headers: (init?.headers ?? {}) as Record<string, string>,
    };
    calls.push(call);
    const h = handlers[`${method} ${url.pathname}`];
    const res: MockResponse = h
      ? typeof h === 'function' ? await h(call) : h
      : problem(404, 'No mock for ' + method + ' ' + url.pathname, 'not_found');
    return new Response(JSON.stringify(res.body ?? null), {
      status: res.status ?? 200,
      headers: { 'Content-Type': 'application/json' },
    });
  });
  vi.stubGlobal('fetch', fn);
  return { calls, fn, callsTo: (key: string) => calls.filter((c) => `${c.method} ${c.path}` === key) };
}

export function deferred<T>() {
  let resolve!: (v: T) => void;
  const promise = new Promise<T>((r) => { resolve = r; });
  return { promise, resolve };
}

export function renderApp(ui: ReactElement, opts: { route?: string; path?: string } = {}) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const route = opts.route ?? '/';
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[route]}>
        <BranchProvider>
          {opts.path ? <Routes><Route path={opts.path} element={ui} /></Routes> : ui}
        </BranchProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

export const DHAKA = { id: 1, name: 'Dhaka Main', code: '101' };
export const CTG = { id: 2, name: 'Chattogram', code: '102' };
export const BRANCH_KEY = 'selectedBranchId';
