import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '../api/api';
import type { Branch } from '../api/types';

const STORAGE_KEY = 'selectedBranchId';

interface BranchState {
  branches: Branch[];
  isLoading: boolean;
  error: Error | null;
  selectedBranch: Branch | null;
  selectBranch: (id: number | null) => void;
}

const Ctx = createContext<BranchState | null>(null);

function readStored(): number | null {
  const raw = localStorage.getItem(STORAGE_KEY);
  const n = raw ? Number(raw) : NaN;
  return Number.isInteger(n) ? n : null;
}

export function BranchProvider({ children }: { children: ReactNode }) {
  const [selectedId, setSelectedId] = useState<number | null>(readStored);
  const query = useQuery({ queryKey: ['branches'], queryFn: api.listBranches });
  const branches = query.data ?? [];
  const selectedBranch = branches.find((b) => b.id === selectedId) ?? null;

  // Drop a saved branch that no longer exists (only once the list has loaded).
  useEffect(() => {
    if (query.data && selectedId !== null && !query.data.some((b) => b.id === selectedId)) {
      localStorage.removeItem(STORAGE_KEY);
      setSelectedId(null);
    }
  }, [query.data, selectedId]);

  const selectBranch = useCallback((id: number | null) => {
    if (id === null) localStorage.removeItem(STORAGE_KEY);
    else localStorage.setItem(STORAGE_KEY, String(id));
    setSelectedId(id);
  }, []);

  const value = useMemo<BranchState>(
    () => ({ branches, isLoading: query.isLoading, error: query.error, selectedBranch, selectBranch }),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [query.data, query.isLoading, query.error, selectedBranch, selectBranch],
  );
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

export function useBranch(): BranchState {
  const v = useContext(Ctx);
  if (!v) throw new Error('useBranch must be used inside BranchProvider');
  return v;
}
