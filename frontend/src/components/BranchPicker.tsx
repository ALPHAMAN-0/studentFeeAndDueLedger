import { useState } from 'react';
import { useBranch } from '../branch/BranchContext';

/** A page-level branch select that starts at the sidebar branch. */
export function useBranchPick() {
  const { branches, selectedBranch } = useBranch();
  const [picked, setPicked] = useState<number | null>(null);
  const effective = branches.find((b) => b.id === (picked ?? selectedBranch?.id)) ?? null;
  return { branches, branch: effective, setPicked };
}

export function BranchPicker({
  branches, value, onChange,
}: { branches: { id: number; name: string; code: string }[]; value: number | null; onChange: (id: number | null) => void }) {
  return (
    <label>
      <span>Branch</span>
      <select value={value === null ? '' : String(value)} onChange={(e) => onChange(e.target.value ? Number(e.target.value) : null)}>
        <option value="">Select a branch</option>
        {branches.map((b) => <option key={b.id} value={b.id}>{b.name} ({b.code})</option>)}
      </select>
    </label>
  );
}
