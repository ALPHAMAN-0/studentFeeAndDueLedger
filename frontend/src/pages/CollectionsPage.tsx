import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '../api/api';
import { formatCount, formatDhakaDateTime, formatTaka, todayInDhaka } from '../lib/format';
import { BranchPicker, useBranchPick } from '../components/BranchPicker';
import { Empty, PageHeader, QueryState } from '../components/ui';

export function CollectionsPage() {
  const { branches, branch, setPicked } = useBranchPick();
  const [date, setDate] = useState(() => todayInDhaka());
  const report = useQuery({
    queryKey: ['collections', branch?.id, date],
    queryFn: () => api.collections(branch!.id, date),
    enabled: !!branch && !!date,
  });
  const r = report.data;

  return (
    <div>
      <PageHeader title="Daily collection" />
      <div className="toolbar">
        <BranchPicker branches={branches} value={branch?.id ?? null} onChange={setPicked} />
        <label>
          <span>Date (Bangladesh)</span>
          <input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </label>
      </div>
      {!branch ? (
        <Empty>Choose a branch to see its collection report.</Empty>
      ) : !date ? (
        <Empty>Choose a date.</Empty>
      ) : (
        <QueryState query={report} what="collection report">
          {r && (
            <>
              <div className="stats">
                <div className="stat"><span>Payments</span><strong data-testid="payment-count">{formatCount(r.paymentCount)}</strong></div>
                <div className="stat stat-paid"><span>Total collected</span><strong data-testid="total-collected">{formatTaka(r.totalCollected)}</strong></div>
                <div className="stat"><span>Reversals</span><strong data-testid="reversal-count">{formatCount(r.reversalCount)}</strong></div>
                <div className="stat stat-reversed"><span>Total reversed</span><strong data-testid="total-reversed">{formatTaka(r.totalReversed)}</strong></div>
                <div className="stat stat-net"><span>Net collection</span><strong data-testid="net">{formatTaka(r.netCollection)}</strong></div>
              </div>
              <h2>Payments</h2>
              {r.payments.length === 0 ? (
                <Empty>No payments on this day.</Empty>
              ) : (
                <div className="table-wrap">
                  <table className="stack-table" role="table">
                    <thead role="rowgroup"><tr role="row"><th role="columnheader">Receipt no.</th><th role="columnheader">Student</th><th role="columnheader" className="num">Amount</th><th role="columnheader">Received at</th></tr></thead>
                    <tbody role="rowgroup">
                      {r.payments.map((p) => (
                        <tr role="row" key={p.paymentId}>
                          <td role="cell" data-label="Receipt no."><span className="code">{p.receiptNo}</span></td>
                          <td role="cell" data-label="Student">{p.studentName}</td>
                          <td role="cell" data-label="Amount" className="num">{formatTaka(p.amount)}</td>
                          <td role="cell" data-label="Received at" className="nowrap">{formatDhakaDateTime(p.receivedAt)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
              <h2>Reversals</h2>
              {r.reversals.length === 0 ? (
                <Empty>No reversals on this day.</Empty>
              ) : (
                <div className="table-wrap">
                  <table className="stack-table" role="table">
                    <thead role="rowgroup">
                      <tr role="row"><th role="columnheader">Receipt no.</th><th role="columnheader">Student</th><th role="columnheader" className="num">Amount</th><th role="columnheader">Reason</th><th role="columnheader">Reversed at</th><th role="columnheader">Originally received at</th></tr>
                    </thead>
                    <tbody role="rowgroup">
                      {r.reversals.map((v) => (
                        <tr role="row" key={v.reversalId}>
                          <td role="cell" data-label="Receipt no."><span className="code">{v.receiptNo}</span></td>
                          <td role="cell" data-label="Student">{v.studentName}</td>
                          <td role="cell" data-label="Amount" className="num amount-reversed">{formatTaka(v.amount)}</td>
                          <td role="cell" data-label="Reason" className="cell-wide">{v.reason}</td>
                          <td role="cell" data-label="Reversed at" className="nowrap">{formatDhakaDateTime(v.reversedAt)}</td>
                          <td role="cell" data-label="Originally received at" className="nowrap">{formatDhakaDateTime(v.paymentReceivedAt)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          )}
        </QueryState>
      )}
    </div>
  );
}
