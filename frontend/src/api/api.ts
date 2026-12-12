import { apiRequest } from './client';
import type {
  AdmissionRequest, Branch, CollectionReport, Course, DueReport, Payment, Program, Reversal,
  StudentDetails, StudentSummary,
} from './types';

export const api = {
  listBranches: () => apiRequest<Branch[]>('/branches'),
  createBranch: (name: string) => apiRequest<Branch>('/branches', { method: 'POST', body: { name } }),
  listPrograms: () => apiRequest<Program[]>('/programs'),
  createProgram: (name: string, courses: { name: string; fee: number }[]) =>
    apiRequest<Program>('/programs', { method: 'POST', body: { name, courses } }),
  changeFee: (courseId: number, fee: number) =>
    apiRequest<Course>(`/courses/${courseId}`, { method: 'PATCH', body: { fee } }),
  admit: (req: AdmissionRequest, idempotencyKey: string) =>
    apiRequest<StudentDetails>('/students', { method: 'POST', body: req, idempotencyKey }),
  listStudents: (search: string) =>
    apiRequest<StudentSummary[]>(search ? `/students?search=${encodeURIComponent(search)}` : '/students'),
  getStudent: (id: number | string) => apiRequest<StudentDetails>(`/students/${id}`),
  takePayment: (
    studentId: number,
    body: { branchId: number; amount: number; receivedAt?: string },
    idempotencyKey: string,
  ) => apiRequest<Payment>(`/students/${studentId}/payments`, { method: 'POST', body, idempotencyKey }),
  reversePayment: (paymentId: number, body: { reason: string; branchId?: number }, idempotencyKey: string) =>
    apiRequest<Reversal>(`/payments/${paymentId}/reversal`, { method: 'POST', body, idempotencyKey }),
  collections: (branchId: number, date: string) =>
    apiRequest<CollectionReport>(`/branches/${branchId}/collections?date=${encodeURIComponent(date)}`),
  dues: (branchId: number) => apiRequest<DueReport>(`/branches/${branchId}/dues`),
};
