import type { StudentDetails } from '../api/types';
import { formatTaka } from '../lib/format';

export function CourseTable({ student }: { student: StudentDetails }) {
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr><th>Course</th><th className="num">Fee</th><th className="num">Discount</th><th className="num">Payable</th></tr>
        </thead>
        <tbody>
          {student.courses.map((c) => (
            <tr key={c.courseId}>
              <td>{c.name}</td>
              <td className="num">{formatTaka(c.fee)}</td>
              <td className="num discount">{formatTaka(c.discount)}</td>
              <td className="num">{formatTaka(c.payable)}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th>Total</th>
            <th className="num">{formatTaka(student.totalFee)}</th>
            <th className="num discount">{formatTaka(student.totalDiscount)}</th>
            <th className="num">{formatTaka(student.totalPayable)}</th>
          </tr>
        </tfoot>
      </table>
    </div>
  );
}
