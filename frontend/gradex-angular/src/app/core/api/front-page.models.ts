/** Standalone front-page scanning: a front page read locally, checked by a person and saved. */
export type FrontPageStatus = 'review' | 'saved' | 'cancelled';
export type FrontPageFieldName =
  | 'barcode' | 'serialNumber' | 'rollNumber' | 'rollNumberInWords' | 'candidateName' | 'examinationName' | 'examDate'
  | 'subjectName' | 'subjectCode' | 'technology' | 'paperType' | 'candidateSignature' | 'superintendentSignature';
/** Read: confident enough to keep. Unclear: under 85%, a person must check it. Missing: nothing was read. */
export type FrontPageFieldState = 'read' | 'unclear' | 'missing';

export interface FrontPageListItem {
  id: number; number: string; status: FrontPageStatus; barcode: string | null; serialNumber: string | null; rollNumber: string | null;
  subjectCode: string | null; toCheck: number; uploadedAt: string; uploadedBy: string | null; savedAt: string | null; savedBy: string | null;
}
export interface FrontPageField {
  field: FrontPageFieldName; extractedValue: string | null; confidence: number; state: FrontPageFieldState; evidence: string | null;
  value: string | null; corrected: boolean; checked: boolean;
}
export interface FrontPage {
  id: number; number: string; status: FrontPageStatus; fileName: string; contentType: string; sizeBytes: number; engine: string | null;
  readError: string | null; readMilliseconds: number; fields: FrontPageField[]; sameRollAndSubjectAccepted: boolean;
  uploadedAt: string; uploadedBy: string | null; savedAt: string | null; savedBy: string | null;
  cancelledAt: string | null; cancelledBy: string | null; cancelReason: string | null; canChange: boolean; rowVersion: string;
}
export interface FrontPageSummary { inReview: number; savedToday: number; saved: number; }
export interface FrontPageFieldInput { field: FrontPageFieldName; value: string | null; checked: boolean; }
