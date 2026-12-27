import { Component, computed, input } from '@angular/core';
import { CandidateResultStatus, ResultExceptionCategory, SubjectResultStatus } from '../../core/api/result.models';
import { StatusChip, Tone } from '../../shared/status-chip';

export const CANDIDATE_STATUSES: Record<CandidateResultStatus, { label: string; tone: Tone }> = {
  complete: { label: 'Complete', tone: 'good' },
  pending: { label: 'Pending', tone: 'warn' },
  exception: { label: 'Exception', tone: 'bad' },
};
export const SUBJECT_STATUSES: Record<SubjectResultStatus, { label: string; tone: Tone }> = {
  approved: { label: 'Approved', tone: 'good' },
  pending: { label: 'Being evaluated', tone: 'warn' },
  missing: { label: 'No answer book', tone: 'warn' },
  incomplete: { label: 'Other marks missing', tone: 'bad' },
  duplicate: { label: 'Approved twice', tone: 'bad' },
  invalid: { label: 'Does not fit', tone: 'bad' },
};
export const EXCEPTION_CATEGORIES: Record<ResultExceptionCategory, string> = {
  missingSubjectMarks: 'Missing subject marks',
  pendingEvaluation: 'Pending evaluation',
  unapprovedSubjectResult: 'Unapproved subject result',
  duplicateResult: 'Duplicate result',
  invalidRegistration: 'Invalid registration',
  incorrectMaximumMarks: 'Incorrect maximum marks',
  marksExceedMaximum: 'Marks outside the maximum',
  incompleteRegistration: 'Incomplete registration',
  missingComponent: 'Practical or other marks missing',
  calculationMismatch: 'Calculation mismatch',
};
export const CATEGORY_KEYS = Object.keys(EXCEPTION_CATEGORIES) as ResultExceptionCategory[];

@Component({ selector: 'gx-candidate-result-status', imports: [StatusChip], template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>` })
export class CandidateResultStatusChip {
  readonly status = input.required<CandidateResultStatus>();
  protected readonly info = computed(() => CANDIDATE_STATUSES[this.status()]);
}

@Component({ selector: 'gx-subject-result-status', imports: [StatusChip], template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>` })
export class SubjectResultStatusChip {
  readonly status = input.required<SubjectResultStatus>();
  protected readonly info = computed(() => SUBJECT_STATUSES[this.status()]);
}

/** Saves a downloaded file under its name. */
export function saveFile(blob: Blob, name: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
