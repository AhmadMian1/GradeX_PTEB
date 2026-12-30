import { Component, Pipe, PipeTransform, input } from '@angular/core';
import { FrontPageFieldName, FrontPageFieldState, FrontPageStatus } from '../../core/api/front-page.models';
import { StatusChip, Tone } from '../../shared/status-chip';

export const FRONT_PAGE_STATUSES: Record<FrontPageStatus, { label: string; tone: Tone }> = {
  review: { label: 'Waiting for review', tone: 'warn' },
  saved: { label: 'Saved', tone: 'good' },
  cancelled: { label: 'Cancelled', tone: 'neutral' },
};

export const FIELD_STATES: Record<FrontPageFieldState, { label: string; tone: Tone }> = {
  read: { label: 'Read', tone: 'good' },
  unclear: { label: 'Unclear', tone: 'warn' },
  missing: { label: 'Not found', tone: 'bad' },
};

export interface FieldInfo { label: string; hint: string; group: 'answer book' | 'candidate' | 'examination' | 'signatures'; signature?: boolean; maxLength: number; }

/** The printed boxes on the PBTE answer-book front page, in the order a person reads them. */
export const FRONT_PAGE_FIELDS: Record<FrontPageFieldName, FieldInfo> = {
  barcode: { label: 'Barcode', hint: 'The number decoded from the barcode sticker.', group: 'answer book', maxLength: 30 },
  serialNumber: { label: 'Serial number (Sr. No.)', hint: 'The printed number under the barcode. It must match the barcode.', group: 'answer book', maxLength: 30 },
  rollNumber: { label: 'Roll number', hint: 'Digits only, as written in the roll number boxes.', group: 'candidate', maxLength: 12 },
  rollNumberInWords: { label: 'Roll number in words', hint: 'Must say the same number as the roll number.', group: 'candidate', maxLength: 200 },
  candidateName: { label: 'Candidate name', hint: 'Read only from a "Candidate\'s Name" row. Where the page has none, type it only from an official record.', group: 'candidate', maxLength: 150 },
  examinationName: { label: 'Examination', hint: 'For example "DAE Annual Examination 2026".', group: 'examination', maxLength: 150 },
  examDate: { label: 'Date of examination', hint: 'Written as on the page; saved as a date.', group: 'examination', maxLength: 30 },
  subjectName: { label: 'Subject', hint: 'The subject name written on the page.', group: 'examination', maxLength: 150 },
  subjectCode: { label: 'Subject code', hint: 'For example ENG-112.', group: 'examination', maxLength: 30 },
  technology: { label: 'Technology / trade', hint: 'For example Electrical Technology.', group: 'examination', maxLength: 150 },
  paperType: { label: 'Paper', hint: 'A or B.', group: 'examination', maxLength: 1 },
  candidateSignature: { label: "Candidate's signature", hint: 'Only whether a signature is there.', group: 'signatures', signature: true, maxLength: 20 },
  superintendentSignature: { label: "Superintendent's signature", hint: 'Only whether a signature is there.', group: 'signatures', signature: true, maxLength: 20 },
};
export const FIELD_GROUPS = ['answer book', 'candidate', 'examination', 'signatures'] as const;

@Component({
  selector: 'gx-front-page-status',
  imports: [StatusChip],
  template: `<gx-status [tone]="info().tone">{{ info().label }}</gx-status>`,
})
export class FrontPageStatusChip {
  readonly status = input.required<FrontPageStatus>();
  protected info = () => FRONT_PAGE_STATUSES[this.status()];
}

@Pipe({ name: 'fieldLabel' })
export class FieldLabelPipe implements PipeTransform {
  transform(field: FrontPageFieldName): string { return FRONT_PAGE_FIELDS[field]?.label ?? field; }
}
