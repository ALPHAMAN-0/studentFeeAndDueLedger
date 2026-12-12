import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen, within } from '@testing-library/react';
import { DuesPage } from './DuesPage';
import { renderApp, mockApi, ok, DHAKA, BRANCH_KEY } from '../test/utils';

afterEach(() => vi.unstubAllGlobals());

const REPORT = {
  branch: DHAKA,
  programs: [
    { programId: 1, programName: 'Web Development - Spring 2027 Batch', studentCount: 3, totalPayable: 76500, totalPaid: 20000, totalDue: 56500 },
  ],
  studentCount: 3, totalPayable: 76500, totalPaid: 20000, totalDue: 56500,
};

describe('DuesPage', () => {
  it('shows a row per program and totals for the selected branch', async () => {
    localStorage.setItem(BRANCH_KEY, '1');
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /branches/1/dues': ok(REPORT) });
    renderApp(<DuesPage />);
    const row = (await screen.findByText('Web Development - Spring 2027 Batch')).closest('tr')!;
    expect(within(row).getByText('3')).toBeInTheDocument();
    expect(within(row).getByText('৳76,500')).toBeInTheDocument();
    expect(within(row).getByText('৳20,000')).toBeInTheDocument();
    expect(within(row).getByText('৳56,500')).toBeInTheDocument();
    const total = screen.getByText('Total').closest('tr')!;
    expect(within(total).getByText('৳56,500')).toBeInTheDocument();
  });

  it('shows an empty state without programs', async () => {
    localStorage.setItem(BRANCH_KEY, '1');
    mockApi({ 'GET /branches': ok([DHAKA]), 'GET /branches/1/dues': ok({ ...REPORT, programs: [] }) });
    renderApp(<DuesPage />);
    expect(await screen.findByText(/no students admitted/i)).toBeInTheDocument();
  });

  it('asks to choose a branch first', async () => {
    mockApi({ 'GET /branches': ok([DHAKA]) });
    renderApp(<DuesPage />);
    expect(await screen.findByText(/choose a branch/i)).toBeInTheDocument();
  });
});
