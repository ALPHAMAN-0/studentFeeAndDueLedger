export interface Branch { id: number; name: string; code: string }
export interface Course { id: number; programId: number; name: string; fee: number }
export interface Program { id: number; name: string; courses: Course[] }
export interface Reversal {
  id: number;
  paymentId: number;
  reason: string;
  reversedAt: string;
  branch: Branch;
  performedAtBranch: Branch | null;
}
export interface Payment {
  id: number;
  studentId: number;
  receiptNo: string;
  amount: number;
  receivedAt: string;
  recordedAt: string;
  branch: Branch;
  reversal: Reversal | null;
}
export interface StudentSummary {
  id: number;
  name: string;
  mobile: string;
  branch: Branch;
  program: { id: number; name: string };
  discountPercent: number;
  totalPayable: number;
  totalPaid: number;
  due: number;
  admittedAt: string;
}
export interface StudentCourseLine { courseId: number; name: string; fee: number; discount: number; payable: number }
export interface StudentDetails extends StudentSummary {
  courses: StudentCourseLine[];
  totalFee: number;
  totalDiscount: number;
  payments: Payment[];
}
export interface CollectionPaymentRow {
  paymentId: number; receiptNo: string; studentId: number; studentName: string; amount: number; receivedAt: string;
}
export interface CollectionReversalRow {
  reversalId: number; paymentId: number; receiptNo: string; studentId: number; studentName: string;
  amount: number; reason: string; reversedAt: string; paymentReceivedAt: string;
}
export interface CollectionReport {
  branch: Branch; date: string; timeZone: string;
  payments: CollectionPaymentRow[]; reversals: CollectionReversalRow[];
  paymentCount: number; totalCollected: number; reversalCount: number; totalReversed: number; netCollection: number;
}
export interface DueReportProgram {
  programId: number; programName: string; studentCount: number; totalPayable: number; totalPaid: number; totalDue: number;
}
export interface DueReport {
  branch: Branch; programs: DueReportProgram[];
  studentCount: number; totalPayable: number; totalPaid: number; totalDue: number;
}
export interface AdmissionRequest {
  name: string; mobile: string; branchId: number; programId: number; courseIds: number[]; discountPercent: number;
}
