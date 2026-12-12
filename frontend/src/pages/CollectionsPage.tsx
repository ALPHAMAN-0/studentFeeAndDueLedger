import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '../api/api';
import { formatDhakaDateTime, formatTaka, todayInDhaka } from '../lib/format';
import { BranchPicker, useBranchPick } from '../components/BranchPicker';
import { Empty, QueryState } from '../components/ui';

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
      <h1>দৈনিক collection (Daily collection)</h1>
      <div className="toolbar">
        <BranchPicker branches={branches} value={branch?.id ?? null} onChange={setPicked} />{' '}
        <label>
          Date (Bangladesh){' '}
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
              <div className="totals">
                <div>Payments <strong data-testid="payment-count">{r.paymentCount}</strong></div>
                <div>Total collected <strong data-testid="total-collected">{formatTaka(r.totalCollected)}</strong></div>
                <div>Reversals <strong data-testid="reversal-count">{r.reversalCount}</strong></div>
                <div>Total reversed <strong data-testid="total-reversed">{formatTaka(r.totalReversed)}</strong></div>
                <div className="due">Net collection <strong data-testid="net">{formatTaka(r.netCollection)}</strong></div>
              </div>
              <h2>Payments</h2>
              {r.payments.length === 0 ? (
                <Empty>No payments on this day.</Empty>
              ) : (
                <table>
                  <thead><tr><th>Receipt no.</th><th>Student</th><th className="num">Amount</th><th>Received at</th></tr></thead>
                  <tbody>
                    {r.payments.map((p) => (
                      <tr key={p.paymentId}>
                        <td>{p.receiptNo}</td><td>{p.studentName}</td>
                        <td className="num">{formatTaka(p.amount)}</td><td>{formatDhakaDateTime(p.receivedAt)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
              <h2>Reversals</h2>
              {r.reversals.length === 0 ? (
                <Empty>No reversals on this day.</Empty>
              ) : (
                <table>
                  <thead>
                    <tr><th>Receipt no.</th><th>Student</th><th className="num">Amount</th><th>Reason</th><th>Reversed at</th><th>Originally received at</th></tr>
                  </thead>
                  <tbody>
                    {r.reversals.map((v) => (
                      <tr key={v.reversalId}>
                        <td>{v.receiptNo}</td><td>{v.studentName}</td><td className="num">{formatTaka(v.amount)}</td>
                        <td>{v.reason}</td><td>{formatDhakaDateTime(v.reversedAt)}</td><td>{formatDhakaDateTime(v.paymentReceivedAt)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </>
          )}
        </QueryState>
      )}
    </div>
  );
}
