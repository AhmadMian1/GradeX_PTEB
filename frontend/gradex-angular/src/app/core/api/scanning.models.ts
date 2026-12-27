/** Mirrors backend/GradeX.Application/Features/Scanning. Enum values arrive in camelCase. */

export type BatchStatus = 'draft' | 'open' | 'closed';
export type AnswerBookStatus = 'uploaded' | 'processing' | 'barcodeVerificationPending' | 'barcodeVerified' | 'coverVerificationPending'
  | 'candidateVerificationPending' | 'pageVerificationPending' | 'exception' | 'manualReview' | 'verified' | 'approved' | 'readyForEvaluation' | 'rejected'
  | 'awaitingAnswerPages';
export type ScannedFileStatus = 'received' | 'processing' | 'processed' | 'failed' | 'removed' | 'sorting' | 'sorted' | 'unmatched';
/** book: a whole book in one upload. firstPage: step 1. answerPages: step 2, added to a book or sorted out of a pile. pile: step 2, pages of many books. */
export type ScannedFileKind = 'book' | 'firstPage' | 'answerPages' | 'pile';
export type BarcodeValidation = 'valid' | 'unreadable' | 'notInInventory' | 'otherExamination' | 'voided' | 'alreadyUsed' | 'duplicateInBatch';
export type BarcodeSource = 'scanned' | 'manual';
export type BarcodeInventoryStatus = 'issued' | 'voided';
export type CoverField = 'barcodeSerial' | 'rollNumber' | 'rollNumberInWords' | 'examinationName' | 'examDate' | 'subjectName' | 'subjectCode' | 'technology'
  | 'paperType' | 'candidateSignature' | 'superintendentSignature' | 'marksTable';
export type CoverFieldChangeType = 'extracted' | 'corrected' | 'confirmed';
export type CheckResult = 'passed' | 'failed' | 'manualReview';
export type PageContent = 'written' | 'blank' | 'uncertain';
export type Readability = 'good' | 'poor' | 'unreadable';
export type PageClassification = 'written' | 'blank' | 'unreadable' | 'damaged' | 'rotated' | 'suspectedDuplicate' | 'uncertain';
export type ClassificationSource = 'system' | 'person';
export type InventoryStatus = 'complete' | 'suspectedIncomplete' | 'uncertain' | 'confirmedMissing';
export type AnomalyType = 'suspectedDuplicate' | 'damaged' | 'unreadable' | 'poorQuality' | 'rotated' | 'uncertainContent' | 'uncertainOrder'
  | 'suspectedIncomplete' | 'confirmedMissing';
export type AnomalyStatus = 'open' | 'resolved';
export type ExceptionSeverity = 'warning' | 'critical';
export type ExceptionStatus = 'open' | 'resolved';
export type ExceptionType = 'processingFailed' | 'barcodeUnreadable' | 'barcodeNotInInventory' | 'barcodeOtherExamination' | 'barcodeVoided' | 'barcodeAlreadyUsed'
  | 'barcodeDuplicateInBatch' | 'rollNumberUnreadable' | 'rollNumberNotFound' | 'registrationCancelled' | 'notRegisteredForSubject' | 'duplicateCandidateBook'
  | 'technologyMismatch' | 'examinationMismatch' | 'dateMismatch' | 'subjectMismatch' | 'subjectCodeMismatch' | 'paperMismatch' | 'lowConfidence'
  | 'missingCoverField' | 'missingSignature' | 'marksAlreadyEntered' | 'duplicatePage' | 'damagedPage' | 'unreadablePage' | 'rotatedPage' | 'uncertainPage'
  | 'pageOrder' | 'incompleteBooklet' | 'returnedByApprover' | 'pageFromOtherBook' | 'pageBarcodeUnreadable';
/** Whether the barcode on an inside page carries the serial number of the cover. */
export type PageBarcodeStatus = 'notChecked' | 'matched' | 'otherBook' | 'unreadable';
export type ExceptionResolution = 'corrected' | 'accepted' | 'rejected';
export type ApprovalDecision = 'approved' | 'rejected' | 'returned';
export type JobStatus = 'queued' | 'running' | 'completed' | 'failed';

export interface StatusCount { status: AnswerBookStatus; count: number; }
export interface Option { id: number; name: string; }

export interface ScanningKpis {
  totalBatches: number; openBatches: number; booksUploaded: number; processing: number; verified: number; pendingVerification: number; barcodeFailed: number;
  pageExceptions: number; onHold: number; readyForAi: number; approved: number; rejected: number;
  pagesReceived: number; pagesWritten: number; pagesBlank: number; pagesUnaccounted: number;
}
export interface ScanActivity { id: number; occurredAt: string; actor: string | null; action: string; description: string; entityType: string | null; entityId: string | null; }
export interface ScanningDashboard { kpis: ScanningKpis; byStatus: StatusCount[]; recentActivity: ScanActivity[]; }

export interface BatchListItem {
  id: number; batchNumber: string; examinationId: number; examinationCode: string; session: string; subjectCode: string; subjectName: string; paperType: string;
  examDate: string | null; technology: string | null; centre: string | null; scanDate: string; operator: string; status: BatchStatus;
  books: number; processing: number; pending: number; exceptions: number; verified: number; approved: number; createdAt: string;
}
export interface Batch {
  id: number; batchNumber: string; examinationId: number; examinationCode: string; examinationName: string; session: string; paperId: number; paperTitle: string;
  subjectCode: string; subjectName: string; paperType: string; examDate: string | null; technologyId: number | null; technology: string | null; centre: string | null;
  scanDate: string; operatorId: number; operator: string; description: string | null; status: BatchStatus; createdAt: string; openedAt: string | null; closedAt: string | null;
  files: number; books: StatusCount[]; openExceptions: number; rowVersion: string;
}
export interface PaperOption { id: number; title: string; subjectCode: string; subjectName: string; paperType: string; examDate: string | null; technologies: Option[]; }
export interface ScanExaminationOption { id: number; code: string; name: string; session: string; centres: string[]; papers: PaperOption[]; }

export interface UploadedFile { fileName: string; sizeBytes: number; pageCount: number; answerBookId: number | null; answerBookCode: string | null; error: string | null; }
export interface UploadResult { accepted: number; failed: number; files: UploadedFile[]; }
/** A pile of answer pages of many books, and how far sorting it into its books got. */
export interface AnswerPile {
  id: number; fileName: string; pageCount: number; status: ScannedFileStatus; sorted: number; unmatched: number; error: string | null; uploadedAt: string; uploadedBy: string | null;
}
/** A page of a pile that no answer book was found for; reason says why. */
export interface UnmatchedPage { id: number; pileId: number; fileName: string; page: number; barcode: string | null; reason: string; uploadedAt: string; }
export interface AnswerPages { piles: AnswerPile[]; unmatched: UnmatchedPage[]; }

export interface BarcodeInventoryItem {
  id: number; examinationId: number; examinationCode: string; serial: string; centre: string | null; status: BarcodeInventoryStatus; voidReason: string | null;
  answerBookId: number | null; answerBookCode: string | null; createdAt: string;
}
export interface BarcodeInventorySummary { examinationId: number; examinationCode: string; issued: number; used: number; voided: number; }
export interface BarcodeImportRow { line: number; serial: string | null; error: string | null; }
export interface BarcodeImportResult { added: number; alreadyListed: number; failed: number; problems: BarcodeImportRow[]; }

export interface AnswerBookListItem {
  id: number; code: string; batchId: number; batchNumber: string; barcodeSerial: string | null; barcodeValidation: BarcodeValidation | null; rollNumber: string | null;
  candidateName: string | null; subjectCode: string; paperType: string; pageCount: number; writtenPages: number; blankPages: number; unaccountedPages: number;
  inventoryStatus: InventoryStatus; status: AnswerBookStatus; statusReason: string | null; openExceptions: number; criticalExceptions: number;
  createdAt: string; processedAt: string | null;
}
export interface ScannedFile {
  id: number; fileName: string; contentType: string; sizeBytes: number; pageCount: number; sha256: string; status: ScannedFileStatus; error: string | null;
  uploadedAt: string; uploadedBy: string | null; kind: ScannedFileKind; fromPage: number;
}
export interface CoverFieldValue {
  field: CoverField; label: string; value: string | null; extractedValue: string | null; confidence: number | null; evidence: string | null; hasImage: boolean;
  isConfirmed: boolean; needsReview: boolean; isRequired: boolean;
}
export interface Check { name: string; result: CheckResult; }
export interface VerificationFinding { check: string; item: string; expected: string | null; found: string | null; result: CheckResult; message: string; }
export interface Verification { id: number; verifiedAt: string; requestedBy: string | null; outcome: CheckResult; checks: Check[]; findings: VerificationFinding[]; }
export interface AnswerBook {
  id: number; code: string; status: AnswerBookStatus; statusReason: string | null;
  batchId: number; batchNumber: string; batchStatus: BatchStatus; examinationId: number; examinationCode: string; examinationName: string; session: string;
  paperId: number; paperTitle: string; subjectCode: string; subjectName: string; paperType: string; examDate: string | null; paperVersionId: number | null; paperVersionNumber: number | null;
  barcodeSerial: string | null; barcodeValidation: BarcodeValidation | null; barcodeMessage: string | null; barcodeInventoryId: number | null;
  rollNumber: string | null; registrationId: number | null; candidateId: number | null; candidateName: string | null; registrationNumber: string | null; fatherName: string | null;
  technology: string | null; registrationSubjectId: number | null;
  pageCount: number; writtenPages: number; blankPages: number; unaccountedPages: number; inventoryStatus: InventoryStatus; inventoryNote: string | null;
  files: ScannedFile[]; coverFields: CoverFieldValue[]; verification: Verification | null; openExceptions: number; criticalExceptions: number;
  createdAt: string; uploadedBy: string | null; processedAt: string | null; verifiedAt: string | null; approvedAt: string | null; approvedBy: string | null; readyAt: string | null;
  rejectedAt: string | null; rejectedBy: string | null; isProcessing: boolean; rowVersion: string;
}
export interface Anomaly { id: number; pageId: number | null; type: AnomalyType; status: AnomalyStatus; description: string; detectedAt: string; resolution: string | null; }
export interface AnswerBookPage {
  id: number; scanSequence: number; documentPageNumber: number | null; scannedFileId: number; filePage: number; isCover: boolean; classification: PageClassification;
  detectedContent: PageContent; confidence: number; inkCoverage: number; sharpness: number; contrast: number; readability: Readability; rotationDegrees: number;
  isDamaged: boolean; duplicateOfSequence: number | null; note: string | null; isAccountedFor: boolean; isReviewed: boolean; reviewedBy: string | null; reviewedAt: string | null;
  anomalies: Anomaly[]; barcodeValue: string | null; barcodeStatus: PageBarcodeStatus; barcodePageNumber: number | null;
}
export interface PageInventory {
  answerBookId: number; code: string; received: number; written: number; blank: number; flagged: number; unaccounted: number; status: InventoryStatus; note: string | null;
  pages: AnswerBookPage[]; bookAnomalies: Anomaly[];
}
export interface BarcodeRecord {
  id: number; serial: string | null; source: BarcodeSource; confidence: number | null; format: string | null; pageSequence: number | null; hasImage: boolean;
  evidence: string | null; validation: BarcodeValidation; reason: string | null; userName: string | null; recordedAt: string;
}
export interface CoverChange {
  id: number; field: CoverField; type: CoverFieldChangeType; oldValue: string | null; newValue: string | null; originalConfidence: number | null; reason: string | null;
  userName: string | null; occurredAt: string;
}
export interface ClassificationChange {
  id: number; pageId: number; scanSequence: number; oldClassification: PageClassification | null; newClassification: PageClassification; source: ClassificationSource;
  confidence: number | null; reason: string | null; userName: string | null; occurredAt: string;
}
export interface ProcessingJob { id: number; status: JobStatus; attempts: number; engine: string | null; error: string | null; requestedAt: string; requestedBy: string | null; completedAt: string | null; }
export interface ApprovalRecord { id: number; decision: ApprovalDecision; comment: string | null; decidedBy: string; decidedAt: string; }
export interface AnswerBookHistory {
  barcodes: BarcodeRecord[]; coverChanges: CoverChange[]; classifications: ClassificationChange[]; verifications: Verification[]; jobs: ProcessingJob[]; approvals: ApprovalRecord[];
}
export interface CoverFieldInput { field: CoverField; value: string | null; isConfirmed: boolean; }

export interface ChecklistItem { number: number; title: string; passed: boolean; detail: string; }
export interface ApprovalChecklist {
  answerBookId: number; code: string; status: AnswerBookStatus; items: ChecklistItem[]; allPassed: boolean; isMaker: boolean; canApprove: boolean; blocker: string | null;
  evaluationPackageReady: boolean; packageProblem: string | null;
}
export interface ReadyBook {
  id: number; code: string; batchNumber: string; barcodeSerial: string | null; rollNumber: string; candidateName: string; registrationNumber: string; examinationCode: string;
  subjectCode: string; subjectName: string; paperType: string; paperVersionNumber: number; pageCount: number; writtenPages: number; blankPages: number;
  status: AnswerBookStatus; approvedAt: string | null; approvedBy: string | null; readyAt: string | null;
}

export interface BookException {
  id: number; answerBookId: number; answerBookCode: string; batchId: number; batchNumber: string; type: ExceptionType; severity: ExceptionSeverity; status: ExceptionStatus;
  field: CoverField | null; pageId: number | null; pageSequence: number | null; description: string; expected: string | null; found: string | null; raisedAt: string;
  resolvedAt: string | null; resolvedBy: string | null; resolution: ExceptionResolution | null; resolutionNote: string | null; canAccept: boolean; remedy: string;
}
export interface ExceptionTypeCount { type: ExceptionType; severity: ExceptionSeverity; count: number; }
export interface ExceptionSummary { open: number; critical: number; warnings: number; booksOnHold: number; byType: ExceptionTypeCount[]; }
