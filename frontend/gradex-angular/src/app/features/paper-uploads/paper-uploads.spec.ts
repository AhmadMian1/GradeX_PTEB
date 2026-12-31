import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { PaperField, PaperUpload, PaperUploadField } from '../../core/api/academic.models';
import { PaperUploadsApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permission, Permissions } from '../../core/auth/permissions';
import { PAPER_FIELDS, PaperUploadReview } from './paper-upload-review';
import { MAXIMUM_UPLOAD_BYTES, fileSize, uploadProblem } from './paper-upload-list';

const file = (name: string, type: string, size: number) => new File([new Uint8Array(size)], name, { type });

describe('question paper upload checks', () => {
  it('accepts PDF, JPG and PNG files up to 20 MB', () => {
    expect(uploadProblem(file('paper.pdf', 'application/pdf', 1000))).toBeNull();
    expect(uploadProblem(file('scan.JPG', '', 1000))).toBeNull();
    expect(uploadProblem(file('scan.png', 'image/png', MAXIMUM_UPLOAD_BYTES))).toBeNull();
  });

  it('refuses other formats, empty files and large files before sending them', () => {
    expect(uploadProblem(file('paper.docx', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', 1000))).toContain('PDF, JPG or PNG');
    expect(uploadProblem(file('paper.pdf', 'application/pdf', 0))).toContain('empty');
    expect(uploadProblem(file('paper.pdf', 'application/pdf', MAXIMUM_UPLOAD_BYTES + 1))).toContain('at most 20 MB');
  });

  it('shows sizes people can read', () => {
    expect(fileSize(2_500_000)).toBe('2.4 MB');
    expect(fileSize(300)).toBe('1 KB');
  });

  it('offers all twelve required details plus start time, passing marks of a new subject and instructions', () => {
    expect(PAPER_FIELDS.map(([f]) => f)).toEqual(['examinationName', 'session', 'examDate', 'startTime', 'programme', 'board', 'technology', 'subjectName',
      'subjectCode', 'paperType', 'duration', 'totalMarks', 'passingMarks', 'centres', 'instructions']);
  });
});

describe('PaperUploadReview', () => {
  const field = (f: PaperField, value: string | null, extra: Partial<PaperUploadField> = {}): PaperUploadField => ({
    field: f, value, extractedValue: value, confidence: 0.95, page: 1, evidence: null, isConfirmed: false, isOptional: false, needsReview: false, issue: null, enteredByPerson: false, note: null, ...extra,
  });
  const upload = (fields: PaperUploadField[], extra: Partial<PaperUpload> = {}): PaperUpload => ({
    id: 7, fileName: 'math.pdf', contentType: 'application/pdf', sizeBytes: 90_000, pageCount: 2, status: 'needsReview', error: null, createdAt: '2026-12-01T09:00:00Z',
    uploadedBy: 'Ali Raza', verifiedAt: null, verifiedBy: null, examinationId: null, paperId: null, paperVersionId: null, fields, outcome: null, isComplete: false, rowVersion: 'AA', ...extra,
  });

  async function show(u: PaperUpload, permissions: Permission[] = [Permissions.papersManage, Permissions.examinationsManage]) {
    URL.createObjectURL = vi.fn(() => 'blob:page');
    URL.revokeObjectURL = vi.fn();
    const saved: unknown[] = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { can: (...p: Permission[]) => p.some(x => permissions.includes(x)) } },
        {
          provide: PaperUploadsApi, useValue: {
            get: () => of(u), history: () => of({ runs: [], changes: [] }), page: () => of(new Blob()),
            saveFields: (_: number, fields: unknown) => { saved.push(fields); return of(undefined); },
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(PaperUploadReview);
    fixture.componentRef.setInput('id', 7);
    await fixture.whenStable();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return {
      fixture, host, saved, text: () => host.textContent!,
      button: (label: string) => [...host.querySelectorAll('button')].find(b => b.textContent!.includes(label)),
    };
  }

  it('flags values read with low confidence and shows where they were found', async () => {
    const view = await show(upload([
      field('subjectCode', 'MATH-113'),
      field('totalMarks', '60', { confidence: 0.62, needsReview: true, evidence: 'Max. Marks: 60', page: 1 }),
      field('centres', null, { extractedValue: null, confidence: null, needsReview: true }),
    ]));
    expect(view.text()).toContain('High confidence, 95%');
    expect(view.text()).toContain('Low confidence, 62%');
    expect(view.text()).toContain('Page 1: “Max. Marks: 60”');
    expect(view.text()).toContain('Not found on the paper');
    expect(view.text()).toContain('2 values need your attention');
    expect(view.host.querySelectorAll('.field.flag').length).toBe(2);
  });

  it('shows a corrected value next to what was read', async () => {
    const view = await show(upload([field('subjectCode', 'MATH-113', { extractedValue: 'MATH 1l3', isConfirmed: true })]));
    expect(view.text()).toContain('Read from the paper as “MATH 1l3”');
    expect(view.text()).toContain('Checked by a person');
  });

  it('saves every field with whether a person checked it', async () => {
    const view = await show(upload([field('totalMarks', '60', { confidence: 0.6, needsReview: true })]));
    const box = view.host.querySelector<HTMLInputElement>('mat-checkbox input')!;
    box.click();
    view.fixture.detectChanges();
    view.button('Save draft')!.click();
    await view.fixture.whenStable();
    const sent = view.saved[0] as { field: string; value: string | null; isConfirmed: boolean }[];
    expect(sent).toHaveLength(PAPER_FIELDS.length);
    expect(sent.find(f => f.field === 'totalMarks')).toEqual({ field: 'totalMarks', value: '60', isConfirmed: true });
    expect(sent.find(f => f.field === 'centres')).toEqual({ field: 'centres', value: null, isConfirmed: false });
  });

  it('lets only people who manage examinations save the examination', async () => {
    const view = await show(upload([field('subjectCode', 'MATH-113')]), [Permissions.papersManage]);
    expect(view.button('Save draft')).toBeDefined();
    expect(view.button('Save examination')).toBeUndefined();
  });

  it('shows reading progress instead of the form while the paper is read', async () => {
    const view = await show(upload([], { status: 'processing' }));
    expect(view.text()).toContain('Recognizing text and filling in the details');
    expect(view.button('Save draft')).toBeUndefined();
  });

  it('asks a person for the session, technology and subject code, and says what saving adds to the records', async () => {
    const view = await show(upload([
      field('session', null, { extractedValue: null, confidence: null, needsReview: true, enteredByPerson: true, issue: 'Enter this from the paper.' }),
      field('subjectCode', 'CIT-214', { extractedValue: null, confidence: null, isConfirmed: true, enteredByPerson: true,
        note: 'New subject: CIT-214 Computer Applications (100 marks, passing 40) is added to the official records when you save.' }),
      field('passingMarks', '40', { extractedValue: null, confidence: null, isConfirmed: true, isOptional: true }),
    ]));
    expect(view.text()).toContain('Enter it from the paper');
    expect(view.text()).toContain('Entered by a person');
    expect(view.text()).toContain('New subject: CIT-214 Computer Applications');
    expect(view.text()).toContain('Passing marks (optional)');
  });

  it('hides passing marks until a new subject needs them', async () => {
    const view = await show(upload([field('subjectCode', 'MATH-113')]));
    expect(view.text()).not.toContain('Passing marks');
  });
});
