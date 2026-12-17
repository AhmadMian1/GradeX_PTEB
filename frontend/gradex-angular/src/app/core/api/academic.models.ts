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
  isRegistrationOpen: boolean; subjectCount: number; candidateCount: number;
}
export interface ExaminationSubject { id: number; subjectId: number; code: string; name: string; maximumMarks: number; passingMarks: number; candidateCount: number; }
export interface ExaminationTechnology { technologyId: number; name: string; subjects: ExaminationSubject[]; }
export interface ExaminationDetail {
  id: number; code: string; name: string; academicSessionId: number; session: string; startDate: string; endDate: string; status: ExaminationStatus;
  isRegistrationOpen: boolean; nextStatuses: ExaminationStatus[]; canPlan: boolean; candidateCount: number; technologies: ExaminationTechnology[]; rowVersion: string;
}
export interface Scheduled { examDate: string | null; startTime: string | null; durationMinutes: number; }
export interface ScheduleItem extends Scheduled {
  paperId: number; subjectCode: string; subjectName: string; paperType: string; title: string; isApproved: boolean; rowVersion: string;
}

export interface OfficialRollNumber { id: number; rollNumber: string; registrationNumber: string; candidateName: string; fatherName: string | null; technology: string; isRegistered: boolean; }
export interface ImportResult { added: number; updated: number; unchanged: number; errors: string[]; }
export interface BulkRegistrationResult { registered: number; skipped: string[]; }

export interface CandidateListItem {
  id: number; registrationNumber: string; fullName: string; fatherName: string | null; technology: string; isActive: boolean;
  latestRollNumber: string | null; latestExamination: string | null;
}
export interface RegisteredSubject {
  examinationSubjectId: number; code: string; name: string; maximumMarks: number; papers: { paperId: number; paperType: string; examiner: string | null }[];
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
  subjectName: string; paperType: string; title: string; versions: VersionSummary[]; rowVersion: string;
}
export type AnswerType = 'short' | 'long' | 'numerical' | 'diagram';
export interface Question {
  id: number; number: string; fullNumber: string; text: string; answerType: AnswerType; maximumMarks: number; isCompulsory: boolean; choiceGroup: string | null;
  attemptCount: number | null; attemptRule: string | null; sortOrder: number; children: Question[]; rowVersion: string;
}
export interface PaperPart {
  id: number; sortOrder: number; title: string; instructions: string | null; maximumMarks: number; attemptCount: number | null; attemptRule: string;
  questions: Question[]; rowVersion: string;
}
export interface PaperVersion {
  id: number; paperId: number; versionNumber: number; status: DocumentStatus; totalMarks: number; instructions: string | null; parts: PaperPart[];
  issues: string[]; rowVersion: string;
}

export interface MarkableQuestion { id: number; part: string; number: string; text: string; answerType: AnswerType; maximumMarks: number; }
export interface Answer {
  modelAnswer: string; acceptedAlternatives: string[]; keyPoints: string[]; numericalAnswer: number | null; unit: string | null; solution: string | null;
  diagramRequirements: string | null; rowVersion: string;
}
export interface RubricRule {
  points: { description: string; marks: number }[]; partialMarkingRules: string | null; alternativeMethods: string[]; commonMistakes: string[];
  numericalTolerance: number | null; toleranceType: 'absolute' | 'percent'; rowVersion: string;
}
/** An answer key fills `answer`, a rubric fills `rule`. */
export interface MarkingRow { question: MarkableQuestion; answer?: Answer | null; rule?: RubricRule | null; issue: string | null; }
export interface MarkingDocument { id: number; paperVersionId: number; versionNumber: number; status: DocumentStatus; rows: MarkingRow[]; rowVersion: string; }

export type AssignmentStatus = 'assigned' | 'inProgress' | 'completed' | 'cancelled';
export interface Assignment {
  id: number; examinerId: number; examiner: string; examinationId: number; examinationCode: string; paperId: number; subjectCode: string; subjectName: string;
  paperType: string; paperVersion: number; workload: number; allocated: number; assignedOn: string; status: AssignmentStatus; rowVersion: string;
}
export interface AssignmentDetail { assignment: Assignment; nextStatuses: AssignmentStatus[]; books: number; unallocated: number; }
export interface AllocatedBook { id: number; rollNumber: string; technology: string; }
export interface ExaminerOption extends Option { username: string; openAssignments: number; openWorkload: number; }
