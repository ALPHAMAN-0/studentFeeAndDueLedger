import { describe, it, expect, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { QueryState } from './ui';
import { ApiError } from '../api/client';

const failure = new ApiError('Cannot reach the server. Check that the backend is running, then try again.', 0, 'network_error');

describe('QueryState', () => {
  it('shows only the error when nothing has loaded yet', () => {
    render(<QueryState query={{ isLoading: false, error: failure, data: undefined, refetch: vi.fn() }} what="student"><p>The page</p></QueryState>);
    expect(screen.getByRole('alert')).toHaveTextContent('Cannot reach the server');
    expect(screen.queryByText('The page')).not.toBeInTheDocument();
  });

  it('keeps the page (and a payment receipt on it) when only a refresh fails', () => {
    render(<QueryState query={{ isLoading: false, error: failure, data: { id: 5 }, refetch: vi.fn() }} what="student"><p>The page</p></QueryState>);
    expect(screen.getByText('The page')).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('Cannot reach the server');
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument();
  });
});
