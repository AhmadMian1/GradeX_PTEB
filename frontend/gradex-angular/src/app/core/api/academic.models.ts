export interface Option { id: number; name: string; }

export interface AcademicSession { id: number; name: string; startDate: string; endDate: string; isActive: boolean; examinationCount: number; rowVersion: string; }
export interface Technology { id: number; code: string; name: string; isActive: boolean; subjectCount: number; rowVersion: string; }
export interface Subject { id: number; code: string; name: string; maximumMarks: number; passingMarks: number; isActive: boolean; technologies: Option[]; rowVersion: string; }
export interface SubjectOption extends Option { code: string; technologyIds: number[]; }
export interface AcademicOptions { sessions: Option[]; technologies: Option[]; subjects: SubjectOption[]; }

export type ExaminationStatus = 'draft' | 'scheduled' | 'inProgress' | 'completed' | 'cancelled';
export interface ExaminationOption extends Option { code: string; status: ExaminationStatus; isRegistrationOpen: boolean; }
export interface ExaminationListItem {
  id: number; code: string; name: string; session: string; startDate: string; endDate: string; status: ExaminationStatus;
  isRegistrationOpen: boolean; subjectCount: number; candidateCount: number; programme: string | null;
}
export interface ExaminationSubject { id: number; subjectId: number; code: string; name: string; maximumMarks: number; passingMarks: number; candidateCount: number; }
export interface ExaminationTechnology { technologyId: number; name: string; subjects: ExaminationSubject[]; }
export interface ExaminationDetail {
  id: number; code: string; name: string; academicSessionId: number; session: string; startDate: string; endDate: string; status: ExaminationStatus;
  programme: string | null; board: string | null; centres: string[]; isRegistrationOpen: boolean; nextStatuses: ExaminationStatus[]; canPlan: boolean; candidateCount: number; technologies: ExaminationTechnology[]; rowVersion: string;
}
export interface Scheduled { examDate: string | null; startTime: string | null; durationMinutes: number; }
export interface ScheduleItem extends Scheduled {
  paperId: number; subjectCode: string; subjectName: string; paperType: string; title: string; isApproved: boolean; rowVersion: string;
}

export interface OfficialRollNumber { id: number; rollNumber: string; registrationNumber: string; candidateName: string; fatherName: string | null; technology: string; centre: string | null; subjectCodes: string[]; isRegistered: boolean;
}
export type ImportRowStatus = 'added' | 'updated' | 'unchanged' | 'failed';
export interface ImportRow {
  line: number; rollNumber: string; registrationNumber: string; candidateName: string; fatherName: string | null; technologyCode: string; centre: string | null;
  subjectCodes: string | null; status: ImportRowStatus; problem: string | null;
}
/** `saved` is false when nothing was stored because some rows are wrong. */
export interface ImportResult { added: number; updated: number; unchanged: number; failed: number; saved: boolean; errors: string[]; rows: ImportRow[]; }
export interface BulkRegistrationResult { registered: number; subjectsAdded: number; skipped: string[]; }
export interface SubjectPaper { paperId: number; paperType: string; latestVersion: number; latestStatus: DocumentStatus; approvedVersion: number | null; }
export interface RollNumberSubject { examinationSubjectId: number; code: string; name: string; isEntered: boolean; isRegistered: boolean; papers: SubjectPaper[]; }
export interface RollNumberLookup {
  rollNumber: string; registrationNumber: string; candidateName: string; fatherName: string | null; technologyId: number; technology: string; centre: string | null;
  candidateId: number | null; registrationId: number | null; registrationStatus: RegistrationStatus | null; subjects: RollNumberSubject[]; problems: string[]; canRegister: boolean;
}
export interface ExaminationOverview {
  draft: number; scheduled: number; active: number; completed: number; papersToReview: number; papersReading: number; awaitingApproval: number; registeredCandidates: number;
}
export interface ReadinessCheck { key: string; label: string; isMet: boolean; problems: string[]; }
export interface ReadinessPaper {
  paperId: number; subjectCode: string; subjectName: string; paperType: string; approvedVersion: number | null; hasUpload: boolean; structureConfirmed: boolean;
  keyApproved: boolean; rubricApproved: boolean; candidates: number;
}
export interface Readiness {
  examinationId: number; code: string; name: string; status: ExaminationStatus; canActivate: boolean; checks: ReadinessCheck[]; papers: ReadinessPaper[]; candidates: number;
}

export interface CandidateListItem {
  id: number; registrationNumber: string; fullName: string; fatherName: string | null; technology: string; isActive: boolean;
  latestRollNumber: string | null; latestExamination: string | null;
}
export interface RegisteredSubject {
  examinationSubjectId: number; code: string; name: string; maximumMarks: number; papers: { paperId: number; paperType: string }[];
}
export type RegistrationStatus = 'registered' | 'cancelled';
export interface Registration {
  id: number; examinationId: number; examinationCode: string; examinationName: string; isRegistrationOpen: boolean; technologyId: number; technology: string;
  rollNumber: string; status: RegistrationStatus; subjects: RegisteredSubject[]; rowVersion: string;
}
export interface CandidateDetail {
  id: number; registrationNumber: string; fullName: string; fatherName: string | null; technologyId: number; technology: string; isActive: boolean;
  registrations: Registration[]; rowVersion: string;
}
export interface RegistrationListItem {
  id: number; candidateId: number; rollNumber: string; registrationNumber: string; candidateName: string; examinationCode: string; technology: string;
  subjectCount: number; status: RegistrationStatus;
}

export type DocumentStatus = 'draft' | 'submitted' | 'approved' | 'superseded';
export interface VersionSummary {
  id: number; versionNumber: number; status: DocumentStatus; createdAt: string; createdByName: string | null;
  submittedAt: string | null; submittedByName: string | null; approvedAt: string | null; approvedByName: string | null;
}
export type DocumentEventType = 'created' | 'edited' | 'submitted' | 'withdrawn' | 'rejected' | 'approved';
export interface DocumentEvent { id: number; type: DocumentEventType; userName: string; occurredAt: string; description: string; comment: string | null; }
/** `isOwnWork`: the signed-in user worked on this version and cannot review it. */
export interface DocumentHistory { isOwnWork: boolean; events: DocumentEvent[]; }
export type DocumentKind = 'paper' | 'answerKey' | 'rubric';
export interface PendingApproval {
  kind: DocumentKind; id: number; paperId: number; paperVersionId: number; paperTitle: string; subjectCode: string; examinationCode: string;
  versionNumber: number; submittedAt: string | null; submittedByName: string | null; isOwnWork: boolean;
}
export interface PaperListItem extends Scheduled {
  id: number; examinationCode: string; subjectCode: string; subjectName: string; paperType: string; title: string; totalMarks: number; latestVersion: number;
  latestStatus: DocumentStatus; hasApprovedVersion: boolean; hasApprovedKey: boolean; hasApprovedRubric: boolean;
}
export interface PaperDetail extends Scheduled {
  id: number; examinationId: number; examinationCode: string; examinationName: string; canPlan: boolean; isFinished: boolean; subjectId: number; subjectCode: string;
  subjectName: string; paperType: string; title: string; isLocked: boolean; versions: VersionSummary[]; rowVersion: string;
}
export type AnswerType = 'short' | 'long' | 'numerical' | 'diagram';
export interface Question {
  id: number; number: string; fullNumber: string; text: string; answerType: AnswerType; maximumMarks: number; isCompulsory: boolean; choiceGroup: string | null;
  attemptCount: number | null; attemptRule: string | null; sortOrder: number; sourcePage: number | null; confidence: number | null; reviewReason: string | null;
  children: Question[]; rowVersion: string;
}
export interface PaperPart {
  id: number; sortOrder: number; title: string; instructions: string | null; maximumMarks: number; attemptCount: number | null; attemptRule: string;
  questions: Question[]; rowVersion: string;
}
export interface PaperVersion {
  id: number; paperId: number; versionNumber: number; status: DocumentStatus; totalMarks: number; durationMinutes: number; instructions: string | null;
  sourceUploadId: number | null; sourceFileName: string | null; sourcePageCount: number; structureConfirmedAt: string | null; structureConfirmedByName: string | null;
  questionsToReview: number; parts: PaperPart[]; issues: string[]; rowVersion: string;
}

export interface MarkableQuestion { id: number; part: string; number: string; text: string; answerType: AnswerType; maximumMarks: number; }
export interface Answer {
  modelAnswer: string; acceptedAlternatives: string[]; keyPoints: string[]; numericalAnswer: number | null; unit: string | null; solution: string | null;
  diagramRequirements: string | null; partialMarks: string | null; rowVersion: string;
}
export interface RubricPoint { description: string; marks: number; evidence: string | null; allowsPartial: boolean; }
export interface RubricRule {
  points: RubricPoint[]; partialMarkingRules: string | null; zeroMarkConditions: string | null; alternativeMethods: string[]; commonMistakes: string[];
  numericalTolerance: number | null; toleranceType: 'absolute' | 'percent'; rowVersion: string;
}
/** An answer key fills `answer`, a rubric fills `rule`. */
export interface MarkingRow { question: MarkableQuestion; answer?: Answer | null; rule?: RubricRule | null; issue: string | null; }
/** `instructions` belongs to rubrics only. */
export interface MarkingDocument {
  id: number; paperVersionId: number; versionNumber: number; status: DocumentStatus; instructions?: string | null; rows: MarkingRow[]; rowVersion: string;
}

export type PaperUploadStatus = 'queued' | 'processing' | 'needsReview' | 'failed' | 'verified' | 'discarded';
export type PaperField = 'examinationName' | 'session' | 'examDate' | 'startTime' | 'programme' | 'board' | 'technology' | 'subjectName' | 'subjectCode'
  | 'paperType' | 'duration' | 'totalMarks' | 'centres' | 'instructions' | 'passingMarks';
export interface PaperUploadListItem {
  id: number; fileName: string; sizeBytes: number; pageCount: number; status: PaperUploadStatus; subject: string | null; paperType: string | null;
  createdAt: string; uploadedBy: string | null; paperId: number | null;
}
/** `needsReview`: read with low confidence or not found, and not yet confirmed by a person. `issue`: the value cannot be saved as it is. */
export interface PaperUploadField {
  field: PaperField; value: string | null; extractedValue: string | null; confidence: number | null; page: number | null; evidence: string | null;
  isConfirmed: boolean; isOptional: boolean; needsReview: boolean; issue: string | null;
  /** Typed by a person from the paper, never read by GradeX. */
  enteredByPerson: boolean;
  /** What saving adds to the official records, such as a new subject. */
  note: string | null;
}
export interface PaperUpload {
  id: number; fileName: string; contentType: string; sizeBytes: number; pageCount: number; status: PaperUploadStatus; error: string | null; createdAt: string;
  uploadedBy: string | null; verifiedAt: string | null; verifiedBy: string | null; examinationId: number | null; paperId: number | null; paperVersionId: number | null;
  fields: PaperUploadField[]; outcome: string | null; isComplete: boolean; rowVersion: string;
}
export interface ExtractionRun {
  id: number; status: 'queued' | 'processing' | 'completed' | 'failed'; engine: string | null; meanConfidence: number | null; requestedAt: string;
  requestedBy: string | null; completedAt: string | null; error: string | null;
}
export interface PaperFieldChange {
  id: number; field: PaperField; type: 'extracted' | 'edited' | 'confirmed'; oldValue: string | null; newValue: string | null; confidence: number | null;
  userName: string | null; occurredAt: string;
}
export interface PaperUploadHistory { runs: ExtractionRun[]; changes: PaperFieldChange[]; }
export interface FieldInput { field: PaperField; value: string | null; isConfirmed: boolean; }
export interface VerifiedPaper { examinationId: number; paperId: number; paperVersionId: number; }

/** An uploaded file of official answers, read on this server. `found`: questions it suggests an answer for; `used`: suggestions put into the key. */
export type AnswerKeyFileStatus = 'queued' | 'processing' | 'needsReview' | 'failed';
export interface AnswerKeyFile {
  id: number; answerKeyId: number; fileName: string; sizeBytes: number; pageCount: number; status: AnswerKeyFileStatus; error: string | null; engine: string | null;
  meanConfidence: number | null; uploadedAt: string; uploadedBy: string | null; readAt: string | null; found: number; used: number;
}
/** `needsReview`: read below 85% confidence, so a person must compare it with the file first. `current`: the answer the draft key holds now. */
export interface AnswerKeySuggestion {
  id: number; questionId: number; number: string; questionText: string; answerType: AnswerType; text: string; numericalAnswer: number | null; unit: string | null;
  confidence: number; page: number | null; note: string | null; needsReview: boolean; usedAt: string | null; usedBy: string | null; current: string | null;
}
export interface AnswerKeyFileDetail { file: AnswerKeyFile; keyStatus: DocumentStatus; suggestions: AnswerKeySuggestion[]; missing: string[]; }
export interface UseSuggestion { suggestionId: number; text: string; numericalAnswer: number | null; unit: string | null; checked: boolean; }
