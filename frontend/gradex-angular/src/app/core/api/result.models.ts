/** Phase 5, stages 5.1 to 5.3. Results are provisional (marks and percentage only) until the official PBTE rules are configured. */
export type ResultBatchStatus = 'draft' | 'discarded';
export type CandidateResultStatus = 'complete' | 'pending' | 'exception';
export type SubjectResultStatus = 'approved' | 'pending' | 'missing' | 'incomplete' | 'duplicate' | 'invalid';
export type ResultExceptionCategory =
  | 'missingSubjectMarks' | 'pendingEvaluation' | 'unapprovedSubjectResult' | 'duplicateResult' | 'invalidRegistration' | 'incorrectMaximumMarks'
  | 'marksExceedMaximum' | 'incompleteRegistration' | 'missingComponent' | 'calculationMismatch';

export interface ApprovedSubjectMark {
  markSheetId: number; answerBookId: number; bookCode: string; registrationId: number; rollNumber: string; registrationNumber: string; candidate: string;
  technology: string; subjectId: number; subjectCode: string; subjectName: string; paperType: string; obtainedMarks: number; paperMaximumMarks: number;
  subjectMaximumMarks: number; approvedAt: string; approvedBy: string | null;
}
export interface SubjectProgress {
  examinationSubjectId: number; technology: string; subjectCode: string; subjectName: string; maximumMarks: number;
  registered: number; approved: number; pending: number; missing: number;
}
export interface ResultCheck { key: string; label: string; records: number; failed: number; }
export interface ResultBatchListItem {
  id: number; number: string; examinationId: number; examinationCode: string; examinationName: string; technology: string | null;
  status: ResultBatchStatus; candidates: number; completed: number; validationPassed: boolean | null; compiledAt: string; compiledBy: string;
}
export interface ResultBatch {
  id: number; number: string; examinationId: number; examinationCode: string; examinationName: string; session: string; technologyId: number | null;
  technology: string | null; status: ResultBatchStatus; candidates: number; completed: number; pending: number; exceptions: number;
  totalObtained: number | null; totalMaximum: number; validationPassed: boolean | null; validatedAt: string | null; validatedBy: string | null;
  checks: ResultCheck[]; exceptionsByCategory: Record<string, number>; compiledAt: string; compiledBy: string; discardReason: string | null;
  ruleNote: string; rowVersion: string;
}
export interface CandidateResultListItem {
  id: number; registrationId: number; rollNumber: string; candidate: string; technology: string; status: CandidateResultStatus;
  subjects: number; approvedSubjects: number; obtainedMarks: number | null; maximumMarks: number; percentage: number | null;
}
export interface SubjectResult {
  id: number | null; examinationSubjectId: number; subjectCode: string; subjectName: string; status: SubjectResultStatus; obtainedMarks: number | null;
  paperMaximumMarks: number | null; maximumMarks: number; markSheetId: number | null; answerBookId: number | null; bookCode: string | null;
  approvedAt: string | null; approvedBy: string | null; note: string | null;
}
export interface CandidateResultDetail {
  id: number | null; registrationId: number; rollNumber: string; registrationNumber: string; candidate: string; fatherName: string | null; technology: string;
  status: CandidateResultStatus; obtainedMarks: number | null; maximumMarks: number; percentage: number | null; compiledAt: string; subjects: SubjectResult[];
}
export interface ResultException {
  id: number; check: string; category: ResultExceptionCategory; candidateResultId: number | null; rollNumber: string | null; subjectCode: string | null; message: string;
}
