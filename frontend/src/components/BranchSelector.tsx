import { Link } from 'react-router-dom';
import { useBranch } from '../branch/BranchContext';

export function BranchSelector() {
  const { branches, isLoading, error, selectedBranch, selectBranch } = useBranch();

  if (isLoading) return <p className="branch-selector branch-note">Loading branches...</p>;
  if (error) return <p className="branch-selector branch-note branch-error">{error.message}</p>;
  if (branches.length === 0) {
    return (
      <p className="branch-selector branch-note">
        No branch yet. Go to <Link to="/setup">Setup</Link> to create one.
      </p>
    );
  }
  return (
    <div className="branch-selector">
      <label>
        <span className="branch-label">Your branch</span>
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
    </div>
  );
}
