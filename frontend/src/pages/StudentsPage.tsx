import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { api } from '../api/api';
import { formatTaka } from '../lib/format';
import { useDebounced } from '../lib/useDebounced';
import { IconSearch } from '../components/icons';
import { Empty, PageHeader, QueryState } from '../components/ui';

export function StudentsPage() {
  const [text, setText] = useState('');
  const search = useDebounced(text.trim(), 300);
  const navigate = useNavigate();
  const students = useQuery({
    queryKey: ['students', search],
    queryFn: () => api.listStudents(search),
    placeholderData: keepPreviousData,
  });

  return (
    <div>
      <PageHeader title="Students">
        <label className="search">
          <span className="sr-only">Search by name or mobile</span>
          <IconSearch />
          <input type="search" value={text} onChange={(e) => setText(e.target.value)} placeholder="Search by name or mobile" />
        </label>
      </PageHeader>
      <QueryState query={students} what="students">
        {students.data && students.data.length === 0 ? (
          <Empty>No students found.</Empty>
        ) : (
          <div className="table-wrap">
            <table className="stack-table" role="table">
              <thead role="rowgroup">
                <tr role="row">
                  <th role="columnheader">Name</th><th role="columnheader">Mobile</th><th role="columnheader">Program</th>
                  <th role="columnheader" className="num">Total payable</th><th role="columnheader" className="num">Total paid</th><th role="columnheader" className="num">Due</th>
                </tr>
              </thead>
              <tbody role="rowgroup">
                {students.data?.map((s) => (
                  <tr role="row" key={s.id} className="clickable" onClick={() => navigate(`/students/${s.id}`)}>
                    <td role="cell" className="cell-title"><Link className="row-link" to={`/students/${s.id}`} onClick={(e) => e.stopPropagation()}>{s.name}</Link></td>
                    <td role="cell" data-label="Mobile" className="nowrap">{s.mobile}</td>
                    <td role="cell" data-label="Program">{s.program.name}</td>
                    <td role="cell" data-label="Total payable" className="num">{formatTaka(s.totalPayable)}</td>
                    <td role="cell" data-label="Total paid" className="num">{formatTaka(s.totalPaid)}</td>
                    <td role="cell" data-label="Due" className={`num ${s.due > 0 ? 'amount-due' : 'amount-clear'}`}><strong>{formatTaka(s.due)}</strong></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </QueryState>
    </div>
  );
}
