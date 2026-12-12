import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { CollectionsPage } from './CollectionsPage';
import { renderApp, mockApi, ok, problem, DHAKA, CTG, BRANCH_KEY } from '../test/utils';

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

const REPORT = {
  branch: DHAKA, date: '2026-12-13', timeZone: 'Asia/Dhaka',
  payments: [
    { paymentId: 1, receiptNo: '1010000001', studentId: 5, studentName: 'Rahim Uddin', amount: 5000, receivedAt: '2026-12-12T18:30:00Z' },
  ],
  reversals: [
    { reversalId: 1, paymentId: 2, receiptNo: '1010000002', studentId: 6, studentName: 'Karim Ali', amount: 2000,
      reason: 'Wrong amount entered', reversedAt: '2026-12-12T20:00:00Z', paymentReceivedAt: '2026-12-11T04:30:00Z' },
  ],
  paymentCount: 1, totalCollected: 5000, reversalCount: 1, totalReversed: 2000, netCollection: 3000,
};

describe('CollectionsPage', () => {
  it('defaults to today in Dhaka and the top-bar branch, and renders totals and both tables', async () => {
    // 18:30 UTC is already 13 Dec in Dhaka, but still 12 Dec 13:30 in New York.
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-12T18:30:00Z'));
    localStorage.setItem(BRANCH_KEY, '1');
    const api = mockApi({
      'GET /branches': ok([DHAKA, CTG]),
      'GET /branches/1/collections': ok(REPORT),
    });
    renderApp(<CollectionsPage />);
    expect(await screen.findByLabelText(/^date/i)).toHaveValue('2026-12-13');
    expect(await screen.findByText('Rahim Uddin')).toBeInTheDocument();
    expect(api.callsTo('GET /branches/1/collections')[0].search).toBe('?date=2026-12-13');
    expect(screen.getByLabelText(/^branch/i)).toHaveValue('1');
    expect(screen.getByTestId('payment-count')).toHaveTextContent('1');
    expect(screen.getByTestId('total-collected')).toHaveTextContent('৳5,000');
    expect(screen.getByTestId('reversal-count')).toHaveTextContent('1');
    expect(screen.getByTestId('total-reversed')).toHaveTextContent('৳2,000');
    expect(screen.getByTestId('net')).toHaveTextContent('৳3,000');
    const pay = screen.getByText('1010000001').closest('tr')!;
    expect(within(pay).getByText('13 Dec 2026, 12:30 am')).toBeInTheDocument();
    const rev = screen.getByText('1010000002').closest('tr')!;
    expect(within(rev).getByText('Karim Ali')).toBeInTheDocument();
    expect(within(rev).getByText('Wrong amount entered')).toBeInTheDocument();
    expect(within(rev).getByText('13 Dec 2026, 2:00 am')).toBeInTheDocument();
    expect(within(rev).getByText('11 Dec 2026, 10:30 am')).toBeInTheDocument();
  });

  it('reloads when the date or branch changes', async () => {
    localStorage.setItem(BRANCH_KEY, '1');
    const api = mockApi({
      'GET /branches': ok([DHAKA, CTG]),
      'GET /branches/1/collections': ok(REPORT),
      'GET /branches/2/collections': ok({ ...REPORT, branch: CTG, payments: [], reversals: [], paymentCount: 0, totalCollected: 0, reversalCount: 0, totalReversed: 0, netCollection: 0 }),
    });
    renderApp(<CollectionsPage />);
    await screen.findByText('Rahim Uddin');
    await userEvent.selectOptions(screen.getByLabelText(/^branch/i), '2');
    expect(await screen.findByText(/no payments/i)).toBeInTheDocument();
    expect(screen.getByText(/no reversals/i)).toBeInTheDocument();
    const date = screen.getByLabelText(/^date/i);
    await userEvent.clear(date);
    await userEvent.type(date, '2026-12-01');
    expect(api.callsTo('GET /branches/2/collections').some((c) => c.search === '?date=2026-12-01')).toBe(true);
  });

  it('asks for a branch when none exists or selected', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]) });
    renderApp(<CollectionsPage />);
    expect(await screen.findByText(/choose a branch/i)).toBeInTheDocument();
  });

  it('shows the server problem in plain language', async () => {
    localStorage.setItem(BRANCH_KEY, '1');
    mockApi({
      'GET /branches': ok([DHAKA]),
      'GET /branches/1/collections': problem(400, 'The date is not valid.', 'validation_failed'),
    });
    renderApp(<CollectionsPage />);
    expect(await screen.findByText('The date is not valid.')).toBeInTheDocument();
  });
});
