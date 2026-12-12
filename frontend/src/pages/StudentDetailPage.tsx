import { useEffect, useState, type FormEvent } from 'react';
import { useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../api/api';
import type { Branch, Payment, StudentDetails } from '../api/types';
import { useBranch } from '../branch/BranchContext';
import { formatDhakaDateTime, formatTaka, localInputToDhakaOffset, nowInDhakaInput } from '../lib/format';
import { useLock } from '../lib/useLock';
import { useSubmissionKey } from '../lib/useSubmissionKey';
import { CourseTable } from '../components/StudentBreakdown';
import { ErrorMessage, FieldError, QueryState } from '../components/ui';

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
      <h1>{student.name}</h1>
      <dl className="info">
        <div><dt>Mobile</dt><dd>{student.mobile}</dd></div>
        <div><dt>Program</dt><dd>{student.program.name}</dd></div>
        <div><dt>Admission branch</dt><dd>{branchLabel(student.branch)}</dd></div>
        <div><dt>Admitted at</dt><dd>{formatDhakaDateTime(student.admittedAt)}</dd></div>
        <div><dt>Discount %</dt><dd>{student.discountPercent}%</dd></div>
      </dl>
      <h2>Courses</h2>
      <CourseTable student={student} />
      <div className="totals">
        <div>Total payable <strong data-testid="total-payable">{formatTaka(student.totalPayable)}</strong></div>
        <div>Total paid <strong data-testid="total-paid">{formatTaka(student.totalPaid)}</strong></div>
        <div className="due">Due <strong data-testid="due">{formatTaka(student.due)}</strong></div>
      </div>
      <PaymentForm student={student} />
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
    <section className="card">
      <h2>টাকা নাও (Take payment)</h2>
      {receipt && (
        <p role="status" className="success">
          Payment saved. Receipt no. <strong>{receipt.receiptNo}</strong>, amount <strong>{formatTaka(receipt.amount)}</strong>.
        </p>
      )}
      {fullyPaid && <p className="warning">Fully paid. There is nothing left to collect.</p>}
      {!selectedBranch && <p className="warning">Select your branch at the top of the page to take a payment.</p>}
      {selectedBranch && <p>Taking payment at: <strong>{branchLabel(selectedBranch)}</strong></p>}
      <form onSubmit={submit} noValidate>
        <div className="field">
          <label>
            Amount (taka){' '}
            <input type="number" min={1} step={1} value={amount} disabled={blocked || pay.isPending}
              onChange={(e) => { setAmount(e.target.value); edited(); }} />
          </label>
          <FieldError error={pay.error} field="amount" />
        </div>
        <div className="field">
          <label>
            Received at (Bangladesh time, optional){' '}
            <input type="datetime-local" value={receivedAt} max={nowInDhakaInput()} disabled={blocked || pay.isPending}
              onChange={(e) => { setReceivedAt(e.target.value); edited(); }} />
          </label>
          <FieldError error={pay.error} field="receivedAt" />
        </div>
        {localError && <p role="alert" className="error-text">{localError}</p>}
        <ErrorMessage error={pay.error} />
        <button type="submit" disabled={blocked || pay.isPending}>
          {pay.isPending ? 'Saving payment...' : 'টাকা নাও'}
        </button>
      </form>
    </section>
  );
}

function PaymentsTable({ student }: { student: StudentDetails }) {
  if (student.payments.length === 0) return <p className="muted">No payments yet.</p>;
  return (
    <table>
      <thead>
        <tr><th>Receipt no.</th><th className="num">Amount</th><th>Received at</th><th>Branch</th><th>Status</th><th></th></tr>
      </thead>
      <tbody>
        {student.payments.map((p) => <PaymentRow key={p.id} payment={p} studentId={student.id} />)}
      </tbody>
    </table>
  );
}

function PaymentRow({ payment, studentId }: { payment: Payment; studentId: number }) {
  const [open, setOpen] = useState(false);
  const r = payment.reversal;
  return (
    <>
      <tr className={r ? 'reversed' : undefined}>
        <td>{payment.receiptNo}</td>
        <td className="num">{formatTaka(payment.amount)}</td>
        <td>{formatDhakaDateTime(payment.receivedAt)}</td>
        <td>{branchLabel(payment.branch)}</td>
        <td>
          {r ? (
            <span>
              Reversed: {r.reason} ({formatDhakaDateTime(r.reversedAt)}, {branchLabel(r.performedAtBranch ?? r.branch)})
            </span>
          ) : (
            <span>Active</span>
          )}
        </td>
        <td>
          {!r && !open && (
            <button type="button" aria-label={`Reverse receipt ${payment.receiptNo}`} onClick={() => setOpen(true)}>
              Reverse
            </button>
          )}
        </td>
      </tr>
      {!r && open && (
        <tr>
          <td colSpan={6}>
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
      <label>
        Reason for reversing receipt {payment.receiptNo}{' '}
        <input value={reason} maxLength={500} disabled={reverse.isPending} onChange={(e) => { setReason(e.target.value); key.reset(); reverse.reset(); }} />
      </label>{' '}
      <button type="submit" disabled={!trimmed || reverse.isPending}>
        {reverse.isPending ? 'Reversing...' : 'Confirm reverse'}
      </button>{' '}
      <button type="button" onClick={onClose} disabled={reverse.isPending}>Cancel</button>
      <ErrorMessage error={reverse.error} />
      <FieldError error={reverse.error} field="reason" />
    </form>
  );
}
