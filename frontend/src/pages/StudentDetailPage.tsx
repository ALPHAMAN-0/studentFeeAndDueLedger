import { useEffect, useState, type FormEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../api/api';
import type { Branch, Payment, StudentDetails } from '../api/types';
import { useBranch } from '../branch/BranchContext';
import { formatDhakaDateTime, formatTaka, localInputToDhakaOffset, nowInDhakaInput } from '../lib/format';
import { useLock } from '../lib/useLock';
import { useSubmissionKey } from '../lib/useSubmissionKey';
import { CourseTable } from '../components/StudentBreakdown';
import { ErrorMessage, FieldError, PageHeader, QueryState } from '../components/ui';
import { IconBack } from '../components/icons';

const branchLabel = (b: Branch) => `${b.name} (${b.code})`;

export function StudentDetailPage() {
  const { id } = useParams();
  const student = useQuery({ queryKey: ['student', id], queryFn: () => api.getStudent(id!), enabled: !!id });

  return (
    <QueryState query={student} what="student">
      {student.data && <StudentView student={student.data} />}
    </QueryState>
  );
}

function StudentView({ student }: { student: StudentDetails }) {
  return (
    <div>
      <PageHeader
        title={student.name}
        above={<Link className="back-link" to="/students"><IconBack />All students</Link>}
      />
      <dl className="info">
        <div><dt>Mobile</dt><dd>{student.mobile}</dd></div>
        <div><dt>Program</dt><dd>{student.program.name}</dd></div>
        <div><dt>Admission branch</dt><dd>{branchLabel(student.branch)}</dd></div>
        <div><dt>Admitted at</dt><dd>{formatDhakaDateTime(student.admittedAt)}</dd></div>
        <div><dt>Discount %</dt><dd>{student.discountPercent}%</dd></div>
      </dl>
      <div className="stats">
        <div className="stat"><span>Total payable</span><strong data-testid="total-payable">{formatTaka(student.totalPayable)}</strong></div>
        <div className="stat stat-paid"><span>Total paid</span><strong data-testid="total-paid">{formatTaka(student.totalPaid)}</strong></div>
        <div className={`stat ${student.due > 0 ? 'stat-due' : 'stat-clear'}`}><span>Due</span><strong data-testid="due">{formatTaka(student.due)}</strong></div>
      </div>
      <div className="detail-grid">
        <PaymentForm student={student} />
        <div className="detail-main">
          <h2>Courses</h2>
          <CourseTable student={student} />
        </div>
      </div>
      <h2>Payments</h2>
      <PaymentsTable student={student} />
    </div>
  );
}

function PaymentForm({ student }: { student: StudentDetails }) {
  const { selectedBranch } = useBranch();
  const qc = useQueryClient();
  const key = useSubmissionKey();
  const lock = useLock();
  const [amount, setAmount] = useState('');
  const [receivedAt, setReceivedAt] = useState('');
  const [localError, setLocalError] = useState('');
  const [receipt, setReceipt] = useState<Payment | null>(null);

  const pay = useMutation({
    mutationFn: (body: { branchId: number; amount: number; receivedAt?: string }) =>
      api.takePayment(student.id, body, key.getKey()),
    onSuccess: (payment) => {
      setReceipt(payment);
      setAmount('');
      setReceivedAt('');
      key.reset();
      qc.invalidateQueries({ queryKey: ['student', String(student.id)] });
      qc.invalidateQueries({ queryKey: ['students'] });
    },
    onSettled: () => lock.release(),
  });

  // A different branch is a different request, so it gets a different key.
  const branchId = selectedBranch?.id;
  useEffect(() => { key.reset(); }, [branchId, key]);

  const edited = () => { key.reset(); setLocalError(''); pay.reset(); };

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!selectedBranch || student.due <= 0) return;
    if (!/^\d+$/.test(amount.trim())) {
      setLocalError(amount.trim() === '' ? 'Enter the amount.' : 'The amount must be a whole number of taka.');
      return;
    }
    const n = Number(amount);
    if (n <= 0) return setLocalError('The amount must be more than 0.');
    if (n > student.due) return setLocalError(`The amount is more than the due (${formatTaka(student.due)}).`);
    if (!lock.acquire()) return;
    setLocalError('');
    setReceipt(null);
    const at = localInputToDhakaOffset(receivedAt);
    pay.mutate({ branchId: selectedBranch.id, amount: n, ...(at ? { receivedAt: at } : {}) });
  }

  const fullyPaid = student.due <= 0;
  const blocked = !selectedBranch || fullyPaid;

  return (
    <section className="panel pay-panel">
      <h2>Take payment</h2>
      {receipt && (
        <p role="status" className="notice-success">
          Payment saved. Receipt no. <strong>{receipt.receiptNo}</strong>, amount <strong>{formatTaka(receipt.amount)}</strong>.
        </p>
      )}
      {fullyPaid && <p className="notice-ok">Fully paid. There is nothing left to collect.</p>}
      {!selectedBranch && <p className="warning">Select your branch in the menu to take a payment.</p>}
      {selectedBranch && <p className="context-line">Taking payment at: <strong>{branchLabel(selectedBranch)}</strong></p>}
      <form onSubmit={submit} noValidate>
        <div className="field">
          <label>
            <span>Amount (taka)</span>
            <input type="number" min={1} step={1} inputMode="numeric" value={amount} disabled={blocked || pay.isPending}
              onChange={(e) => { setAmount(e.target.value); edited(); }} />
          </label>
          <FieldError error={pay.error} field="amount" />
        </div>
        <div className="field">
          <label>
            <span>Received at (Bangladesh time, optional)</span>
            <input type="datetime-local" value={receivedAt} max={nowInDhakaInput()} disabled={blocked || pay.isPending}
              onChange={(e) => { setReceivedAt(e.target.value); edited(); }} />
          </label>
          <FieldError error={pay.error} field="receivedAt" />
        </div>
        {localError && <p role="alert" className="error-text">{localError}</p>}
        <ErrorMessage error={pay.error} />
        <button type="submit" className="btn-primary btn-block" disabled={blocked || pay.isPending}>
          {pay.isPending ? 'Saving payment...' : 'Take payment'}
        </button>
      </form>
    </section>
  );
}

function PaymentsTable({ student }: { student: StudentDetails }) {
  if (student.payments.length === 0) return <p className="empty">No payments yet.</p>;
  return (
    <div className="table-wrap">
      <table className="stack-table" role="table">
        <thead role="rowgroup">
          <tr role="row">
            <th role="columnheader">Receipt no.</th><th role="columnheader" className="num">Amount</th><th role="columnheader">Received at</th><th role="columnheader">Branch</th><th role="columnheader">Status</th>
            <th role="columnheader"><span className="sr-only">Actions</span></th>
          </tr>
        </thead>
        <tbody role="rowgroup">
          {student.payments.map((p) => <PaymentRow key={p.id} payment={p} studentId={student.id} />)}
        </tbody>
      </table>
    </div>
  );
}

function PaymentRow({ payment, studentId }: { payment: Payment; studentId: number }) {
  const [open, setOpen] = useState(false);
  const r = payment.reversal;
  return (
    <>
      <tr role="row" className={r ? 'reversed' : undefined}>
        <td role="cell" data-label="Receipt no."><span className="code">{payment.receiptNo}</span></td>
        <td role="cell" data-label="Amount" className="num amount">{formatTaka(payment.amount)}</td>
        <td role="cell" data-label="Received at" className="nowrap">{formatDhakaDateTime(payment.receivedAt)}</td>
        <td role="cell" data-label="Branch">{branchLabel(payment.branch)}</td>
        <td role="cell" data-label="Status" className="cell-wide">
          {r ? (
            <span className="reversal-note">
              Reversed: {r.reason} ({formatDhakaDateTime(r.reversedAt)}, {branchLabel(r.performedAtBranch ?? r.branch)})
            </span>
          ) : (
            <span className="badge badge-active">Active</span>
          )}
        </td>
        <td role="cell" className="actions-cell cell-wide">
          {!r && !open && (
            <button type="button" className="btn-sm btn-danger-outline" aria-label={`Reverse receipt ${payment.receiptNo}`} onClick={() => setOpen(true)}>
              Reverse
            </button>
          )}
        </td>
      </tr>
      {!r && open && (
        <tr role="row" className="reverse-row">
          <td role="cell" colSpan={6} className="cell-wide">
            <ReverseForm payment={payment} studentId={studentId} onClose={() => setOpen(false)} />
          </td>
        </tr>
      )}
    </>
  );
}

function ReverseForm({ payment, studentId, onClose }: { payment: Payment; studentId: number; onClose: () => void }) {
  const { selectedBranch } = useBranch();
  const qc = useQueryClient();
  const key = useSubmissionKey();
  const lock = useLock();
  const [reason, setReason] = useState('');
  const reverse = useMutation({
    mutationFn: (body: { reason: string; branchId?: number }) => api.reversePayment(payment.id, body, key.getKey()),
    onSuccess: () => {
      key.reset();
      onClose();
      qc.invalidateQueries({ queryKey: ['student', String(studentId)] });
      qc.invalidateQueries({ queryKey: ['students'] });
    },
    onSettled: () => lock.release(),
  });
  const trimmed = reason.trim();

  // The branch is part of the request body, so a different branch is a different request with a new key.
  const branchId = selectedBranch?.id;
  useEffect(() => { key.reset(); }, [branchId, key]);

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!trimmed || !lock.acquire()) return;
    reverse.mutate({ reason: trimmed, ...(selectedBranch ? { branchId: selectedBranch.id } : {}) });
  }

  return (
    <form onSubmit={submit} className="reverse-form" noValidate>
      <div className="reverse-fields">
        <label>
          <span>Reason for reversing receipt {payment.receiptNo}</span>
          <input value={reason} maxLength={500} disabled={reverse.isPending} onChange={(e) => { setReason(e.target.value); key.reset(); reverse.reset(); }} />
        </label>
        <button type="submit" className="btn-danger" disabled={!trimmed || reverse.isPending}>
          {reverse.isPending ? 'Reversing...' : 'Confirm reverse'}
        </button>
        <button type="button" className="btn-ghost" onClick={onClose} disabled={reverse.isPending}>Cancel</button>
      </div>
      <ErrorMessage error={reverse.error} />
      <FieldError error={reverse.error} field="reason" />
    </form>
  );
}
