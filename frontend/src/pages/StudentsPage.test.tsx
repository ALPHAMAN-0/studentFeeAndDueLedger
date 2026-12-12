import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { StudentsPage } from './StudentsPage';
import { renderApp, mockApi, ok, DHAKA } from '../test/utils';
import { student } from '../test/fixtures';

afterEach(() => vi.unstubAllGlobals());

const ROW = { ...student(), courses: undefined, payments: undefined };

describe('StudentsPage', () => {
  it('lists students with payable, paid and due', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /students': ok([ROW]) });
    renderApp(<StudentsPage />);
    const row = (await screen.findByText('Rahim Uddin')).closest('tr')!;
    expect(within(row).getByText('01712345678')).toBeInTheDocument();
    expect(within(row).getByText('Web Development - Spring 2027 Batch')).toBeInTheDocument();
    expect(within(row).getByText('৳25,500')).toBeInTheDocument();
    expect(within(row).getByText('৳10,000')).toBeInTheDocument();
    expect(within(row).getByText('৳15,500')).toBeInTheDocument();
    expect(within(row).getByRole('link', { name: 'Rahim Uddin' })).toHaveAttribute('href', '/students/5');
  });

  it('debounces search and calls /students?search=', async () => {
    const api = mockApi({ 'GET /branches': ok([DHAKA]), 'GET /students': ok([ROW]) });
    renderApp(<StudentsPage />);
    await screen.findByText('Rahim Uddin');
    await userEvent.type(screen.getByLabelText(/search/i), 'rah');
    // not yet called with a partial value
    expect(api.callsTo('GET /students').filter((c) => c.search)).toHaveLength(0);
    await waitFor(() => expect(api.callsTo('GET /students').some((c) => c.search === '?search=rah')).toBe(true), {
      timeout: 2000,
    });
    expect(api.callsTo('GET /students').filter((c) => c.search)).toHaveLength(1);
  });

  it('shows an empty state', async () => {
    mockApi({ 'GET /branches': ok([]), 'GET /students': ok([]) });
    renderApp(<StudentsPage />);
    expect(await screen.findByText(/no students found/i)).toBeInTheDocument();
  });

  it('shows a loading state and then a plain error with retry', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('x')));
    renderApp(<StudentsPage />);
    expect(screen.getByText(/loading students/i)).toBeInTheDocument();
    expect(await screen.findByText(/cannot reach the server/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /try again/i })).toBeInTheDocument();
  });
});
