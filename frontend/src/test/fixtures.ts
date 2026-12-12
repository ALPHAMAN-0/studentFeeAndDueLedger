import type { Payment, StudentDetails } from '../api/types';
import { DHAKA, CTG } from './utils';

export const PAY1: Payment = {
  id: 11, studentId: 5, receiptNo: '1010000001', amount: 10000,
  receivedAt: '2026-12-12T04:30:00Z', recordedAt: '2026-12-12T04:30:02Z', branch: DHAKA, reversal: null,
};
export const PAY2_REVERSED: Payment = {
  id: 12, studentId: 5, receiptNo: '1020000001', amount: 2000,
  receivedAt: '2026-12-11T20:00:00Z', recordedAt: '2026-12-11T20:00:01Z', branch: CTG,
  reversal: {
    id: 1, paymentId: 12, reason: 'Wrong student', reversedAt: '2026-12-12T06:00:00Z',
    branch: CTG, performedAtBranch: DHAKA,
  },
};

export function student(overrides: Partial<StudentDetails> = {}): StudentDetails {
  return {
    id: 5, name: 'Rahim Uddin', mobile: '01712345678', branch: DHAKA,
    program: { id: 1, name: 'Web Development - Spring 2027 Batch' },
    discountPercent: 15, totalPayable: 25500, totalPaid: 10000, due: 15500,
    admittedAt: '2026-12-12T04:00:00Z',
    courses: [
      { courseId: 1, name: 'Frontend', fee: 15000, discount: 2250, payable: 12750 },
      { courseId: 2, name: 'Backend', fee: 15000, discount: 2250, payable: 12750 },
    ],
    totalFee: 30000, totalDiscount: 4500,
    payments: [PAY1, PAY2_REVERSED],
    ...overrides,
  };
}
