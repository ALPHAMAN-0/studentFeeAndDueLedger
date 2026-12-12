import { useQuery } from '@tanstack/react-query';
import { api } from '../api/api';
import { formatCount, formatTaka } from '../lib/format';
import { BranchPicker, useBranchPick } from '../components/BranchPicker';
import { Empty, PageHeader, QueryState } from '../components/ui';

/** The share of the payable already paid, as a whole percent, rounded down so 100% means fully paid. Nothing to pay counts as fully paid. */
function paidShare(paid: number, payable: number) {
  return payable > 0 ? Math.min(100, Math.floor((paid / payable) * 100)) : 100;
}

function Collected({ paid, payable }: { paid: number; payable: number }) {
  const pct = paidShare(paid, payable);
  return (
    <span className="meter-cell">
      <span className="meter" aria-hidden="true"><span className="meter-fill" style={{ width: `${pct}%` }} /></span>
      <span className="meter-pct">{pct}%</span>
    </span>
  );
}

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
      <PageHeader title="Due report" />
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
            <div className="table-wrap">
              <table className="stack-table" role="table">
                <thead role="rowgroup">
                  <tr role="row">
                    <th role="columnheader">Program</th><th role="columnheader" className="num">Students</th><th role="columnheader" className="num">Payable</th><th role="columnheader" className="num">Paid</th>
                    <th role="columnheader" className="num">Due</th><th role="columnheader">Collected</th>
                  </tr>
                </thead>
                <tbody role="rowgroup">
                  {r.programs.map((p) => (
                    <tr role="row" key={p.programId}>
                      <td role="cell" className="cell-title">{p.programName}</td>
                      <td role="cell" data-label="Students" className="num">{formatCount(p.studentCount)}</td>
                      <td role="cell" data-label="Payable" className="num">{formatTaka(p.totalPayable)}</td>
                      <td role="cell" data-label="Paid" className="num">{formatTaka(p.totalPaid)}</td>
                      <td role="cell" data-label="Due" className={`num ${p.totalDue > 0 ? 'amount-due' : ''}`}>{formatTaka(p.totalDue)}</td>
                      <td role="cell" data-label="Collected"><Collected paid={p.totalPaid} payable={p.totalPayable} /></td>
                    </tr>
                  ))}
                </tbody>
                <tfoot role="rowgroup">
                  <tr role="row">
                    <th role="rowheader" className="cell-title">Total</th>
                    <th role="cell" data-label="Students" className="num">{formatCount(r.studentCount)}</th>
                    <th role="cell" data-label="Payable" className="num">{formatTaka(r.totalPayable)}</th>
                    <th role="cell" data-label="Paid" className="num">{formatTaka(r.totalPaid)}</th>
                    <th role="cell" data-label="Due" className={`num ${r.totalDue > 0 ? 'amount-due' : ''}`}>{formatTaka(r.totalDue)}</th>
                    <th role="cell" data-label="Collected"><Collected paid={r.totalPaid} payable={r.totalPayable} /></th>
                  </tr>
                </tfoot>
              </table>
            </div>
          ))}
        </QueryState>
      )}
    </div>
  );
}
