/** The three-step, roll-number-driven checking flow: front page, question paper (reference only), answer pages; then checked and approved marks. */
export type CheckingPaperStatus = 'reading' | 'review' | 'ready' | 'failed' | 'replaced';
export type SubmissionStatus = 'draft' | 'queued' | 'evaluating' | 'aiFailed' | 'marked' | 'awaitingApproval' | 'approved' | 'cancelled';
export type SubmissionDecisionType = 'approved' | 'sentBackForCorrection' | 'sentBackForReevaluation';

export interface CheckingQuestion {
  id: number; sequence: number; part: string; partAttemptCount: number | null; number: string; text: string; marks: number; confidence: number;
  reviewReason: string | null; checked: boolean; corrected: boolean;
}
export interface CheckingPaper {
  id: number; number: string; subjectCode: string; examinationName: string | null; version: number; status: CheckingPaperStatus; fileName: string;
  contentType: string; pageCount: number; engine: string | null; readError: string | null; instructions: string | null; questions: CheckingQuestion[];
  totalMarks: number; toCheck: number; uploadedAt: string; uploadedBy: string | null; readyAt: string | null; readyBy: string | null; canChange: boolean; rowVersion: string;
}
export interface CheckingQuestionInput { id: number; text: string; marks: number; checked: boolean; }

export interface SubmissionPage { id: number; pageNumber: number; fileName: string; filePage: number; uploadedAt: string; }
export interface SubmissionPaper { id: number; number: string; status: CheckingPaperStatus; questions: number; totalMarks: number; toCheck: number; }
export interface Submission {
  id: number; number: string; status: SubmissionStatus; rollNumber: string; subjectCode: string; subjectName: string | null; examinationName: string | null;
  paperType: string | null; frontPageId: number; frontPageNumber: string; questionPaper: SubmissionPaper | null; pages: SubmissionPage[]; runs: number;
  aiEngine: string | null; aiError: string | null; sentAt: string | null; evaluatedAt: string | null; finalMarks: number | null; maximumMarks: number | null;
  createdAt: string; createdBy: string | null; canEdit: boolean; canSend: boolean; sendBlocker: string | null; aiConfigured: boolean; rowVersion: string;
}
export interface SubmissionListItem {
  id: number; number: string; status: SubmissionStatus; rollNumber: string; subjectCode: string; subjectName: string | null; pages: number;
  finalMarks: number | null; maximumMarks: number | null; createdAt: string; createdBy: string | null;
}

export interface AiMark {
  run: number; answered: boolean; marks: number; maximumMarks: number; transcript: string | null; pages: number[]; readingConfidence: number;
  markingConfidence: number; reasoning: string | null; feedback: string | null; reviewReason: string | null;
}
export interface CheckedMark { marks: number; reason: string | null; checkedAt: string; checkedBy: string | null; }
export interface MarkingQuestion {
  questionId: number; sequence: number; part: string; partAttemptCount: number | null; number: string; text: string; maximumMarks: number;
  ai: AiMark | null; checked: CheckedMark | null;
}
export interface SubmissionDecision { decision: SubmissionDecisionType; reason: string | null; marks: number | null; decidedAt: string; decidedBy: string | null; }
/** What the checker and the approver see: the SUB number, never the roll number or the name. */
export interface SubmissionMarking {
  id: number; number: string; status: SubmissionStatus; subjectCode: string; subjectName: string | null; paperNumber: string | null; instructions: string | null;
  basis: string; aiEngine: string | null; questions: MarkingQuestion[]; pages: { id: number; pageNumber: number }[]; aiTotal: number; checkedTotal: number | null;
  maximumMarks: number; toCheck: number; decisions: SubmissionDecision[]; finalMarks: number | null; approvedAt: string | null; approvedBy: string | null;
  canCheck: boolean; canApprove: boolean; approvalBlocker: string | null; rowVersion: string;
}
export interface ApprovalQueueItem {
  id: number; number: string; subjectCode: string; subjectName: string | null; checkedTotal: number | null; maximumMarks: number; submittedAt: string | null; submittedBy: string | null;
}
export interface CheckedMarkInput { questionId: number; marks: number; reason: string | null; }
