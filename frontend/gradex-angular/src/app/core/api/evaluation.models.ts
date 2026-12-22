import { Answer, AnswerType, RubricRule } from './academic.models';
import { PageClassification } from './scanning.models';

export type EvaluationStage = 'notEvaluated' | 'queued' | 'running' | 'failed' | 'evaluated' | 'marking' | 'submitted';
export type EvaluationStatus = 'queued' | 'running' | 'completed' | 'failed';

/** Roll number and candidate are filled only for users who may see candidates. */
export interface EvaluationListItem {
  answerBookId: number; code: string; rollNumber: string | null; candidate: string | null; examinationCode: string; subjectCode: string; subjectName: string;
  paperType: string; stage: EvaluationStage; error: string | null; needsReview: number; examiner: string | null; marked: number; questions: number;
  totalMarks: number | null; maximumMarks: number; completedAt: string | null;
}
export interface EvaluationService {
  configured: boolean; automatic: boolean; waiting: number; queued: number; running: number; failed: number; evaluated: number; marking: number; submitted: number;
}

export interface CriterionResult { description: string; maximumMarks: number; marks: number; reason: string; }
/** What the AI recommends for one question. Never a final mark. */
export interface Recommendation {
  id: number; isAnswered: boolean; pages: number[]; transcript: string | null; recommendedMarks: number; readingConfidence: number; mappingConfidence: number;
  markingConfidence: number; criteria: CriterionResult[]; reasoning: string | null; feedback: string | null; needsReview: boolean; reviewReason: string | null;
}
/** The examiner's decision. `counts` is set on submission: false where the attempt rule leaves the question out of the total. */
export interface ExaminerMark { marks: number; reason: string | null; feedback: string | null; counts: boolean | null; markedAt: string; }
/** Writing the AI could not place under any question. */
export interface Unmatched { page: number; transcript: string; note: string; }

export interface ReportQuestion { id: number; number: string; text: string; maximumMarks: number; recommendation: Recommendation | null; mark: ExaminerMark | null; }
export interface ReportPart { title: string; attemptRule: string; maximumMarks: number; marks: number | null; questions: ReportQuestion[]; }
export interface EvaluationReport {
  answerBookId: number; code: string; barcodeSerial: string | null; rollNumber: string | null; candidate: string | null; registrationNumber: string | null;
  technology: string | null; examinationCode: string; examinationName: string; subjectCode: string; subjectName: string; paperType: string; examDate: string | null;
  pageCount: number; writtenPages: number; blankPages: number; stage: EvaluationStage; error: string | null; engine: string | null; evaluatedAt: string | null;
  pagesSent: number[]; pagesWithheld: number[]; recommendedTotal: number | null; totalMarks: number | null; maximumMarks: number; passingMarks: number | null;
  passed: boolean | null; examiner: string | null; submittedAt: string | null; comment: string | null; parts: ReportPart[]; unmatched: Unmatched[];
}

export interface MarkingBook {
  answerBookId: number; code: string; subjectCode: string; subjectName: string; paperType: string; writtenPages: number; evaluation: EvaluationStatus | null;
  needsReview: number; questions: number; marked: number; status: 'inProgress' | 'submitted' | null; totalMarks: number | null; maximumMarks: number; submittedAt: string | null;
}
export interface MarkingQuestion {
  id: number; part: string; number: string; text: string; answerType: AnswerType; maximumMarks: number; attemptRule: string;
  answer: Answer | null; rule: RubricRule | null; recommendation: Recommendation | null; mark: ExaminerMark | null;
}
export interface MarkingPage { number: number; isCover: boolean; readByAi: boolean; classification: PageClassification; }
export interface MarkingDetail {
  answerBookId: number; code: string; subjectCode: string; subjectName: string; paperType: string; status: 'inProgress' | 'submitted' | null; canMark: boolean;
  evaluation: EvaluationStatus | null; notice: string | null; recommendedTotal: number | null; currentTotal: number; maximumMarks: number; comment: string | null;
  submittedAt: string | null; rubricInstructions: string | null; questions: MarkingQuestion[]; pages: MarkingPage[]; unmatched: Unmatched[];
}
export interface MarkInput { marks: number; reason: string | null; feedback: string | null; recommendationId: number | null; }
