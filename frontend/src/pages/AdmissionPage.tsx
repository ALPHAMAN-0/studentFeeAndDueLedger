import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../api/api';
import type { AdmissionRequest, StudentDetails } from '../api/types';
import { useBranch } from '../branch/BranchContext';
import { formatTaka } from '../lib/format';
import { useLock } from '../lib/useLock';
import { useSubmissionKey } from '../lib/useSubmissionKey';
import { CourseTable } from '../components/StudentBreakdown';
import { ErrorMessage, FieldError, Loading, PageHeader, QueryState } from '../components/ui';

export function AdmissionPage() {
  const programs = useQuery({ queryKey: ['programs'], queryFn: api.listPrograms });
  const { selectedBranch, isLoading: branchLoading } = useBranch();
  const qc = useQueryClient();
  const key = useSubmissionKey();
  const lock = useLock();

  const [name, setName] = useState('');
  const [mobile, setMobile] = useState('');
  const [programId, setProgramId] = useState('');
  const [courseIds, setCourseIds] = useState<number[]>([]);
  const [discount, setDiscount] = useState('0');
  const [problems, setProblems] = useState<Record<string, string>>({});
  const [result, setResult] = useState<StudentDetails | null>(null);

  const admit = useMutation({
    mutationFn: (req: AdmissionRequest) => api.admit(req, key.getKey()),
    onSuccess: (student) => {
      setResult(student);
      key.reset();
      setName(''); setMobile(''); setProgramId(''); setCourseIds([]); setDiscount('0');
      qc.invalidateQueries({ queryKey: ['students'] });
    },
    onSettled: () => lock.release(),
  });

  // Any edit means a new submission, so a new Idempotency-Key.
  const edited = () => { key.reset(); setProblems({}); admit.reset(); };

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!selectedBranch) return;
    const p: Record<string, string> = {};
    if (!name.trim()) p.name = 'Enter the student name.';
    if (!mobile.trim()) p.mobile = 'Enter the mobile number.';
    if (!programId) p.program = 'Choose a program.';
    else if (courseIds.length === 0) p.courses = 'Choose at least one course.';
    const d = Number(discount);
    if (discount === '' || Number.isNaN(d) || d < 0 || d > 100 || !/^\d+(\.\d{1,2})?$/.test(discount)) {
      p.discount = 'The discount must be between 0 and 100 (up to 2 decimals).';
    }
    setProblems(p);
    if (Object.keys(p).length > 0) return;
    if (!lock.acquire()) return;
    setResult(null);
    admit.mutate({
      name: name.trim(), mobile: mobile.trim(), branchId: selectedBranch.id,
      programId: Number(programId), courseIds, discountPercent: d,
    });
  }

  return (
    <div className="narrow">
      <PageHeader title="Admission" />
      {result && <AdmissionResult student={result} />}
      <QueryState query={programs} what="programs">
        {branchLoading ? (
          <Loading what="branches" />
        ) : (
          <form onSubmit={submit} className="panel" noValidate>
            {/* Locked while saving: an edit mid-request would swap the Idempotency-Key before the outcome is known. */}
            <fieldset className="bare" disabled={admit.isPending}>
            {!selectedBranch && (
              <p className="warning">Select your branch in the menu before admitting a student.</p>
            )}
            {selectedBranch && <p className="context-line">Admitting at: <strong>{selectedBranch.name} ({selectedBranch.code})</strong></p>}
            <div className="form-grid">
              <div className="field">
                <label><span>Student name</span><input value={name} maxLength={100} autoComplete="off" onChange={(e) => { setName(e.target.value); edited(); }} /></label>
                {problems.name && <span className="field-error">{problems.name}</span>}
                <FieldError error={admit.error} field="name" />
              </div>
              <div className="field">
                <label><span>Mobile</span><input value={mobile} inputMode="tel" autoComplete="off" placeholder="01XXXXXXXXX" onChange={(e) => { setMobile(e.target.value); edited(); }} /></label>
                {problems.mobile && <span className="field-error">{problems.mobile}</span>}
                <FieldError error={admit.error} field="mobile" />
              </div>
            </div>
            <div className="field">
              <label>
                <span>Program</span>
                <select value={programId} onChange={(e) => { setProgramId(e.target.value); setCourseIds([]); edited(); }}>
                  <option value="">Select a program</option>
                  {programs.data?.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
                </select>
              </label>
              {problems.program && <span className="field-error">{problems.program}</span>}
              <FieldError error={admit.error} field="programId" />
            </div>
            {programId && (
              <fieldset>
                <legend>Courses</legend>
                <div className="course-tiles">
                  {programs.data?.find((p) => String(p.id) === programId)?.courses.map((c) => (
                    <label key={c.id} className="check-tile">
                      <input
                        type="checkbox"
                        checked={courseIds.includes(c.id)}
                        onChange={(e) => {
                          setCourseIds(e.target.checked ? [...courseIds, c.id] : courseIds.filter((x) => x !== c.id));
                          edited();
                        }}
                      />
                      <span className="tile-name">{c.name}</span>
                      <span className="sr-only"> - </span>
                      <span className="tile-fee">{formatTaka(c.fee)}</span>
                    </label>
                  ))}
                </div>
                {problems.courses && <span className="field-error">{problems.courses}</span>}
                <FieldError error={admit.error} field="courseIds" />
              </fieldset>
            )}
            <div className="field field-short">
              <label>
                <span>Discount %</span>
                <input type="number" min={0} max={100} step={0.01} value={discount}
                  onChange={(e) => { setDiscount(e.target.value); edited(); }} />
              </label>
              {problems.discount && <span className="field-error">{problems.discount}</span>}
              <FieldError error={admit.error} field="discountPercent" />
            </div>
            </fieldset>
            <ErrorMessage error={admit.error} />
            <FieldError error={admit.error} field="branchId" />
            <div className="form-actions">
              <button type="submit" className="btn-primary" disabled={admit.isPending || !selectedBranch}>
                {admit.isPending ? 'Saving...' : 'Save'}
              </button>
            </div>
          </form>
        )}
      </QueryState>
    </div>
  );
}

function AdmissionResult({ student }: { student: StudentDetails }) {
  return (
    <section aria-label="Admission result" className="card card-success">
      <h2>Admission saved</h2>
      <p className="result-line">
        <Link to={`/students/${student.id}`}>{student.name} (open student page)</Link>
        {' '}- {student.program.name}, discount {student.discountPercent}%
      </p>
      <CourseTable student={student} />
      <div className="summary">
        <p>Total fee: {formatTaka(student.totalFee)}</p>
        <p>Total discount: {formatTaka(student.totalDiscount)}</p>
        <p className="summary-total"><strong>Total payable: {formatTaka(student.totalPayable)}</strong></p>
      </div>
    </section>
  );
}
