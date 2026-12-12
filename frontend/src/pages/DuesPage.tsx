import { useQuery } from '@tanstack/react-query';
import { api } from '../api/api';
import { formatTaka } from '../lib/format';
import { BranchPicker, useBranchPick } from '../components/BranchPicker';
import { Empty, QueryState } from '../components/ui';

export function DuesPage() {
  const { branches, branch, setPicked } = useBranchPick();
  const report = useQuery({
    queryKey: ['dues', branch?.id],
    queryFn: () => api.dues(branch!.id),
    enabled: !!branch,
  });
  const r = report.data;

  return (
    <div>
      <h1>Due report</h1>
      <div className="toolbar">
        <BranchPicker branches={branches} value={branch?.id ?? null} onChange={setPicked} />
      </div>
      {!branch ? (
        <Empty>Choose a branch to see its due report.</Empty>
      ) : (
        <QueryState query={report} what="due report">
          {r && (r.programs.length === 0 ? (
            <Empty>No students admitted at this branch yet.</Empty>
          ) : (
            <table>
              <thead>
                <tr><th>Program</th><th className="num">Students</th><th className="num">Payable</th><th className="num">Paid</th><th className="num">Due</th></tr>
              </thead>
              <tbody>
                {r.programs.map((p) => (
                  <tr key={p.programId}>
                    <td>{p.programName}</td><td className="num">{p.studentCount}</td>
                    <td className="num">{formatTaka(p.totalPayable)}</td><td className="num">{formatTaka(p.totalPaid)}</td>
                    <td className="num">{formatTaka(p.totalDue)}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <th>Total</th><th className="num">{r.studentCount}</th>
                  <th className="num">{formatTaka(r.totalPayable)}</th><th className="num">{formatTaka(r.totalPaid)}</th>
                  <th className="num">{formatTaka(r.totalDue)}</th>
                </tr>
              </tfoot>
            </table>
          ))}
        </QueryState>
      )}
    </div>
  );
}
