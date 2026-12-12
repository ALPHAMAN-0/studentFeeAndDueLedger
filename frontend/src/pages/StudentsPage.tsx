import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { api } from '../api/api';
import { formatTaka } from '../lib/format';
import { useDebounced } from '../lib/useDebounced';
import { Empty, QueryState } from '../components/ui';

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
      <h1>Student তালিকা (Students)</h1>
      <label>
        Search by name or mobile{' '}
        <input type="search" value={text} onChange={(e) => setText(e.target.value)} placeholder="Name or mobile" />
      </label>
      <QueryState query={students} what="students">
        {students.data && students.data.length === 0 ? (
          <Empty>No students found.</Empty>
        ) : (
          <table>
            <thead>
              <tr>
                <th>Name</th><th>Mobile</th><th>Program</th>
                <th className="num">Total payable</th><th className="num">Total paid</th><th className="num">Due</th>
              </tr>
            </thead>
            <tbody>
              {students.data?.map((s) => (
                <tr key={s.id} className="clickable" onClick={() => navigate(`/students/${s.id}`)}>
                  <td><Link to={`/students/${s.id}`} onClick={(e) => e.stopPropagation()}>{s.name}</Link></td>
                  <td>{s.mobile}</td>
                  <td>{s.program.name}</td>
                  <td className="num">{formatTaka(s.totalPayable)}</td>
                  <td className="num">{formatTaka(s.totalPaid)}</td>
                  <td className="num"><strong>{formatTaka(s.due)}</strong></td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </QueryState>
    </div>
  );
}
