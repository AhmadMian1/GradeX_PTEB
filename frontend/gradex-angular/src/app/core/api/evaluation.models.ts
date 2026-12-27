import { Answer, AnswerType, RubricRule } from './academic.models';
import { PageClassification } from './scanning.models';

/**
 * reading: the AI reads the book. mappingReview: a person confirms which question some answers belong to. aiMarking: the confirmed answers are marked.
 * needsCorrection: the automated checks found problems. awaitingApproval / underReview: Physical Examination Control checks the marks.
 * returned: Physical Control sent the book back. approved: the marks are final and locked.
 */
export type EvaluationStage = 'notEvaluated' | 'reading' | 'mappingReview' | 'aiMarking' | 'failed' | 'needsCorrection'
  | 'awaitingApproval' | 'underReview' | 'returned' | 'approved';
/** submitted: approved by Physical Examination Control. */
export type MarkSheetStatus = 'inProgress' | 'submitted' | 'rejected';
/** The newest rejection by Physical Examination Control. */
export interface Rejection { reviewer: string; at: string; reason: string; }
export type EvaluationStatus = 'queued' | 'running' | 'completed' | 'failed';

/** Roll number and candidate are filled only for users who may see candidates. */
export interface EvaluationListItem {
  answerBookId: number; code: string; rollNumber: string | null; candidate: string | null; examinationCode: string; subjectCode: string; subjectName: string;
  paperType: string; stage: EvaluationStage; error: string | null; needsReview: number; answersToCheck: number; problems: number; reviewer: string | null; marked: number; questions: number;
  totalMarks: number | null; maximumMarks: number; completedAt: string | null;
}
export interface StageCount { stage: EvaluationStage; count: number; }
/** reliableConfidence: AI results below it go to a person. */
export interface EvaluationService { configured: boolean; automatic: boolean; reliableConfidence: number; stages: StageCount[]; }
export interface EvaluationSettings { reliableConfidence: number; autoConfirmMappings: boolean; updatedBy: string | null; updatedAt: string | null; }

/** needsReview: waits for a person. unreadable and notAnAnswer are not sent for marking. */
export type ReadAnswerStatus = 'needsReview' | 'confirmed' | 'unreadable' | 'notAnAnswer';
/** A piece of writing as the AI read it. The original text stays; a person's correction is kept beside it. */
export interface ReadAnswer {
  id: number; sequence: number; pages: number[]; transcript: string; correctedTranscript: string | null; readingConfidence: number; note: string | null;
  suggestedQuestionId: number | null; mappingConfidence: number; questionId: number | null; status: ReadAnswerStatus; doubts: string[];
  reviewedBy: string | null; reviewedAt: string | null;
}
export interface ReadAnswerChange {
  readAnswerId: number; sequence: number; changedBy: string; changedAt: string; fromQuestionId: number | null; toQuestionId: number | null;
  fromStatus: ReadAnswerStatus; toStatus: ReadAnswerStatus; textChanged: boolean; reason: string | null;
}
export interface MappingQuestion { id: number; part: string; number: string; text: string; maximumMarks: number; }
export interface MappingPage { number: number; readByAi: boolean; classification: PageClassification; }
/** The newest AI reading of a book. Book code only, never the candidate. */
export interface AnswerReading {
  answerBookId: number; code: string; subjectCode: string; subjectName: string; paperType: string; stage: EvaluationStage; readingId: number | null;
  status: EvaluationStatus | null; engine: string | null; error: string | null; completedAt: string | null; sentForMarkingAt: string | null; canReview: boolean;
  notice: string | null; reliableConfidence: number; questions: MappingQuestion[]; pages: MappingPage[]; answers: ReadAnswer[]; history: ReadAnswerChange[];
}
export interface ReviewAnswerInput { status: ReadAnswerStatus; questionId: number | null; transcript: string | null; reason: string | null; }

export interface CriterionResult { description: string; maximumMarks: number; marks: number; reason: string; }
/** What the AI recommends for one question. Never a final mark. */
export interface Recommendation {
  id: number; isAnswered: boolean; pages: number[]; transcript: string | null; recommendedMarks: number; readingConfidence: number; mappingConfidence: number;
  markingConfidence: number; criteria: CriterionResult[]; reasoning: string | null; feedback: string | null; needsReview: boolean; reviewReason: string | null;
}
/** The final mark given by Physical Examination Control. `counts` is set on submission: false where the attempt rule leaves the question out of the total. */
export interface ExaminerMark { marks: number; reason: string | null; feedback: string | null; counts: boolean | null; markedAt: string; }
/** Writing the AI could not place under any question. */
export interface Unmatched { page: number; transcript: string; note: string; }

export interface ReportQuestion { id: number; number: string; text: string; maximumMarks: number; recommendation: Recommendation | null; mark: ExaminerMark | null; }
export interface ReportPart { title: string; attemptRule: string; maximumMarks: number; marks: number | null; questions: ReportQuestion[]; }
export interface EvaluationReport {
  answerBookId: number; code: string; barcodeSerial: string | null; rollNumber: string | null; candidate: string | null; registrationNumber: string | null;
  technology: string | null; examinationCode: string; examinationName: string; subjectCode: string; subjectName: string; paperType: string; examDate: string | null;
  pageCount: number; writtenPages: number; blankPages: number; stage: EvaluationStage; error: string | null; answersToCheck: number; engine: string | null; evaluatedAt: string | null;
  pagesSent: number[]; pagesWithheld: number[]; recommendedTotal: number | null; totalMarks: number | null; maximumMarks: number; passingMarks: number | null;
  passed: boolean | null; reviewer: string | null; approvedBy: string | null; submittedAt: string | null; comment: string | null;
  problems: string[]; checksAcceptedBy: string | null; checksNote: string | null; lastRejection: Rejection | null; parts: ReportPart[]; unmatched: Unmatched[];
}

/** A book for Physical Examination Control. Book code only, never the candidate. canReview: the signed-in user may check its marks; otherwise blocker says why. canApprove: they may approve or send it back. */
export interface MarkingBook {
  answerBookId: number; code: string; subjectCode: string; subjectName: string; paperType: string; writtenPages: number; stage: EvaluationStage;
  needsReview: number; questions: number; marked: number; reviewer: string | null; totalMarks: number | null; maximumMarks: number; decidedAt: string | null;
  canReview: boolean; blocker: string | null; canApprove: boolean;
}
export type ControlFilter = 'toCheck' | 'approved' | 'returned';
export interface MarkingQuestion {
  id: number; part: string; number: string; text: string; answerType: AnswerType; maximumMarks: number; attemptRule: string;
  answer: Answer | null; rule: RubricRule | null; recommendation: Recommendation | null; mark: ExaminerMark | null;
}
export interface MarkingPage { number: number; isCover: boolean; readByAi: boolean; classification: PageClassification; }
export interface MarkingDetail {
  answerBookId: number; code: string; subjectCode: string; subjectName: string; paperType: string; status: MarkSheetStatus | null; canMark: boolean;
  blocker: string | null; canApprove: boolean; approvalBlocker: string | null; stage: EvaluationStage; notice: string | null; recommendedTotal: number | null; currentTotal: number; maximumMarks: number; comment: string | null;
  submittedAt: string | null; reviewer: string | null; decidedBy: string | null; problems: string[]; checksAcceptedBy: string | null; checksNote: string | null; lastRejection: Rejection | null;
  rubricInstructions: string | null; questions: MarkingQuestion[]; pages: MarkingPage[]; unmatched: Unmatched[];
}
export interface MarkInput { marks: number; reason: string | null; feedback: string | null; recommendationId: number | null; }
