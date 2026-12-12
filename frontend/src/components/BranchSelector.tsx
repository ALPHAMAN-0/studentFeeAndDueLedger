import { Link } from 'react-router-dom';
import { useBranch } from '../branch/BranchContext';

export function BranchSelector() {
  const { branches, isLoading, error, selectedBranch, selectBranch } = useBranch();

  if (isLoading) return <span className="branch-selector">Loading branches...</span>;
  if (error) return <span className="branch-selector error-text">{error.message}</span>;
  if (branches.length === 0) {
    return (
      <span className="branch-selector">
        No branch yet. Go to <Link to="/setup">Setup</Link> to create one.
      </span>
    );
  }
  return (
    <span className="branch-selector">
      <label>
        Branch:{' '}
        <select
          value={selectedBranch ? String(selectedBranch.id) : ''}
          onChange={(e) => selectBranch(e.target.value ? Number(e.target.value) : null)}
        >
          <option value="">Select your branch</option>
          {branches.map((b) => (
            <option key={b.id} value={b.id}>
              {b.name} ({b.code})
            </option>
          ))}
        </select>
      </label>
    </span>
  );
}
