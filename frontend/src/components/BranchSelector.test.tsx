import { describe, it, expect, afterEach, vi } from 'vitest';
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { BranchSelector } from './BranchSelector';
import { useBranch } from '../branch/BranchContext';
import { renderApp, mockApi, ok, DHAKA, CTG, BRANCH_KEY } from '../test/utils';

function Probe() {
  const { selectedBranch } = useBranch();
  return <p data-testid="probe">{selectedBranch ? `branchId=${selectedBranch.id}` : 'none'}</p>;
}

afterEach(() => vi.unstubAllGlobals());

describe('BranchSelector', () => {
  it('lists branches as "Name (code)" and persists the choice to localStorage', async () => {
    mockApi({ 'GET /branches': ok([DHAKA, CTG]) });
    renderApp(<><BranchSelector /><Probe /></>);
    const select = await screen.findByLabelText(/branch/i);
    await screen.findByRole('option', { name: 'Dhaka Main (101)' });
    expect(screen.getByTestId('probe')).toHaveTextContent('none');
    await userEvent.selectOptions(select, '2');
    expect(localStorage.getItem(BRANCH_KEY)).toBe('2');
    expect(screen.getByTestId('probe')).toHaveTextContent('branchId=2');
  });

  it('restores the saved branch on load', async () => {
    localStorage.setItem(BRANCH_KEY, '1');
    mockApi({ 'GET /branches': ok([DHAKA, CTG]) });
    renderApp(<><BranchSelector /><Probe /></>);
    await waitFor(() => expect(screen.getByTestId('probe')).toHaveTextContent('branchId=1'));
    expect(screen.getByLabelText(/branch/i)).toHaveValue('1');
  });

  it('drops a saved branch that no longer exists', async () => {
    localStorage.setItem(BRANCH_KEY, '99');
    mockApi({ 'GET /branches': ok([DHAKA]) });
    renderApp(<><BranchSelector /><Probe /></>);
    await screen.findByRole('option', { name: 'Dhaka Main (101)' });
    await waitFor(() => expect(localStorage.getItem(BRANCH_KEY)).toBeNull());
    expect(screen.getByTestId('probe')).toHaveTextContent('none');
  });

  it('points to Setup when no branch exists', async () => {
    mockApi({ 'GET /branches': ok([]) });
    renderApp(<BranchSelector />);
    expect(await screen.findByText(/no branch yet/i)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /setup/i })).toHaveAttribute('href', '/setup');
  });

  it('shows a plain error when branches cannot be loaded', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('x')));
    renderApp(<BranchSelector />);
    expect(await screen.findByText(/cannot reach the server/i)).toBeInTheDocument();
  });
});
