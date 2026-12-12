import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../api/api';
import type { Course, Program } from '../api/types';
import { formatTaka } from '../lib/format';
import { Empty, ErrorMessage, FieldError, PageHeader, QueryState } from '../components/ui';
import { IconPlus } from '../components/icons';

const WHOLE = /^\d+$/;

export function SetupPage() {
  return (
    <div>
      <PageHeader title="Setup" />
      <div className="setup-grid">
        <BranchSection />
        <ProgramSection />
      </div>
    </div>
  );
}

function BranchSection() {
  const qc = useQueryClient();
  const branches = useQuery({ queryKey: ['branches'], queryFn: api.listBranches });
  const [name, setName] = useState('');
  const [localError, setLocalError] = useState('');
  const create = useMutation({
    mutationFn: (n: string) => api.createBranch(n),
    onSuccess: () => {
      setName('');
      qc.invalidateQueries({ queryKey: ['branches'] });
    },
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    if (create.isPending) return;
    if (!name.trim()) {
      setLocalError('Enter a branch name.');
      return;
    }
    setLocalError('');
    create.mutate(name.trim());
  }

  return (
    <section className="section">
      <h2>Branches</h2>
      <form onSubmit={submit} className="panel" noValidate>
        <div className="form-inline">
          <label>
            <span>Branch name</span>
            <input value={name} maxLength={100} onChange={(e) => { setName(e.target.value); setLocalError(''); create.reset(); }} />
          </label>
          <button type="submit" className="btn-primary" disabled={create.isPending}>
            {create.isPending ? 'Creating...' : 'Create branch'}
          </button>
        </div>
        <FieldError error={create.error} field="name" />
        {localError && <p role="alert" className="error-text">{localError}</p>}
        <ErrorMessage error={create.error} />
      </form>
      <QueryState query={branches} what="branches">
        {branches.data && branches.data.length === 0 ? (
          <Empty>No branches yet. Create the first one above.</Empty>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr><th>Name</th><th>Code</th></tr>
              </thead>
              <tbody>
                {branches.data?.map((b) => (
                  <tr key={b.id}><td>{b.name}</td><td><span className="code">{b.code}</span></td></tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </QueryState>
    </section>
  );
}

interface CourseRow { key: number; name: string; fee: string }

function ProgramSection() {
  const qc = useQueryClient();
  const programs = useQuery({ queryKey: ['programs'], queryFn: api.listPrograms });
  const [name, setName] = useState('');
  const [rows, setRows] = useState<CourseRow[]>([{ key: 1, name: '', fee: '' }]);
  const [nextKey, setNextKey] = useState(2);
  const [localError, setLocalError] = useState('');
  const create = useMutation({
    mutationFn: (v: { name: string; courses: { name: string; fee: number }[] }) => api.createProgram(v.name, v.courses),
    onSuccess: () => {
      setName('');
      setRows([{ key: nextKey, name: '', fee: '' }]);
      setNextKey(nextKey + 1);
      qc.invalidateQueries({ queryKey: ['programs'] });
    },
  });

  const edit = () => { setLocalError(''); create.reset(); };
  const updateRow = (key: number, patch: Partial<CourseRow>) => {
    setRows(rows.map((r) => (r.key === key ? { ...r, ...patch } : r)));
    edit();
  };

  function submit(e: FormEvent) {
    e.preventDefault();
    if (create.isPending) return;
    if (!name.trim()) return setLocalError('Enter a program name.');
    for (const [i, r] of rows.entries()) {
      if (!r.name.trim()) return setLocalError(`Enter a name for course ${i + 1}.`);
      if (!WHOLE.test(r.fee)) return setLocalError(`The fee must be a whole number of taka (course ${i + 1}).`);
    }
    setLocalError('');
    create.mutate({ name: name.trim(), courses: rows.map((r) => ({ name: r.name.trim(), fee: Number(r.fee) })) });
  }

  return (
    <section className="section">
      <h2>Programs</h2>
      <form onSubmit={submit} className="panel" noValidate>
        <div className="field">
          <label>
            <span>Program name</span>
            <input value={name} maxLength={200} onChange={(e) => { setName(e.target.value); edit(); }} />
          </label>
          <FieldError error={create.error} field="name" />
        </div>
        <fieldset>
          <legend>Courses</legend>
          {rows.map((r, i) => (
            <div key={r.key} className="course-row">
              <input
                aria-label={`Course ${i + 1} name`}
                placeholder="Course name"
                value={r.name}
                maxLength={100}
                onChange={(e) => updateRow(r.key, { name: e.target.value })}
              />
              <input
                aria-label={`Course ${i + 1} fee`}
                placeholder="Fee (taka)"
                type="number"
                min={0}
                value={r.fee}
                onChange={(e) => updateRow(r.key, { fee: e.target.value })}
              />
              <button
                type="button"
                className="btn-ghost"
                aria-label={`Remove course ${i + 1}`}
                disabled={rows.length === 1}
                onClick={() => { setRows(rows.filter((x) => x.key !== r.key)); edit(); }}
              >
                Remove
              </button>
              <FieldError error={create.error} field={`courses[${i}].name`} />
              <FieldError error={create.error} field={`courses[${i}].fee`} />
            </div>
          ))}
          <button
            type="button"
            className="btn-sm"
            onClick={() => { setRows([...rows, { key: nextKey, name: '', fee: '' }]); setNextKey(nextKey + 1); }}
          >
            <IconPlus />
            Add course
          </button>
        </fieldset>
        {localError && <p role="alert" className="error-text">{localError}</p>}
        <ErrorMessage error={create.error} />
        <div className="form-actions">
          <button type="submit" className="btn-primary" disabled={create.isPending}>
            {create.isPending ? 'Creating...' : 'Create program'}
          </button>
        </div>
      </form>
      <QueryState query={programs} what="programs">
        {programs.data && programs.data.length === 0 ? (
          <Empty>No programs yet. Create the first one above.</Empty>
        ) : (
          <div className="program-list">
            {programs.data?.map((p) => <ProgramCard key={p.id} program={p} />)}
          </div>
        )}
      </QueryState>
    </section>
  );
}

function ProgramCard({ program }: { program: Program }) {
  return (
    <div className="card card-flush">
      <div className="card-head">
        <h3>{program.name}</h3>
        <span className="pill">{program.courses.length} {program.courses.length === 1 ? 'course' : 'courses'}</span>
      </div>
      <table>
        <thead>
          <tr><th>Course</th><th className="num">Current fee</th><th><span className="sr-only">Actions</span></th></tr>
        </thead>
        <tbody>
          {program.courses.map((c) => <CourseRowView key={c.id} course={c} />)}
        </tbody>
      </table>
    </div>
  );
}

function CourseRowView({ course }: { course: Course }) {
  const qc = useQueryClient();
  const [editing, setEditing] = useState(false);
  const [fee, setFee] = useState(String(course.fee));
  const [localError, setLocalError] = useState('');
  const change = useMutation({
    mutationFn: (f: number) => api.changeFee(course.id, f),
    onSuccess: () => {
      setEditing(false);
      qc.invalidateQueries({ queryKey: ['programs'] });
    },
  });

  function save() {
    if (change.isPending) return;
    if (!WHOLE.test(fee)) return setLocalError('The fee must be a whole number of taka.');
    setLocalError('');
    change.mutate(Number(fee));
  }

  return (
    <tr>
      <td>{course.name}</td>
      <td className="num">{formatTaka(course.fee)}</td>
      <td className="actions-cell">
        {editing ? (
          <div className="inline-edit">
            <input
              type="number"
              min={0}
              aria-label={`New fee for ${course.name}`}
              value={fee}
              onChange={(e) => { setFee(e.target.value); setLocalError(''); change.reset(); }}
            />
            <button type="button" className="btn-sm btn-primary" aria-label={`Save fee for ${course.name}`} disabled={change.isPending} onClick={save}>
              Save
            </button>
            <button type="button" className="btn-sm btn-ghost" onClick={() => { setEditing(false); change.reset(); setLocalError(''); setFee(String(course.fee)); }}>
              Cancel
            </button>
            {localError && <span className="field-error">{localError}</span>}
            <ErrorMessage error={change.error} />
            <FieldError error={change.error} field="fee" />
          </div>
        ) : (
          <button type="button" className="btn-sm" aria-label={`Change fee for ${course.name}`} onClick={() => { setFee(String(course.fee)); setEditing(true); }}>
            Change fee
          </button>
        )}
      </td>
    </tr>
  );
}
