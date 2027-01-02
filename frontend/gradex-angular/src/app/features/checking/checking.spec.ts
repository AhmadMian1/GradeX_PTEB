import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Submission, SubmissionMarking } from '../../core/api/checking.models';
import { CheckingApi } from '../../core/api/checking.services';
import { AuthService } from '../../core/auth/auth.service';
import { CheckingMarks, checkedTotal } from './checking-marks';
import { CheckingPagesStep, MAXIMUM_PAGES_BYTES, moved, pagesProblem } from './checking-pages-step';
import { MAXIMUM_PAPER_BYTES, paperProblem } from './checking-paper-step';

const file = (name: string, type: string, size: number) => ({ name, type, size }) as File;

describe('checking upload checks', () => {
  it('accepts a PDF, JPG or PNG question paper up to 20 MB', () => {
    expect(paperProblem(file('paper.pdf', 'application/pdf', MAXIMUM_PAPER_BYTES))).toBeNull();
    expect(paperProblem(file('paper.docx', '', 1000))).toContain('PDF, JPG or PNG');
    expect(paperProblem(file('paper.pdf', 'application/pdf', MAXIMUM_PAPER_BYTES + 1))).toContain('at most 20 MB');
  });

  it('accepts several answer-page files up to 100 MB together', () => {
    expect(pagesProblem([file('p1.jpg', 'image/jpeg', 1000), file('p2.png', 'image/png', 1000), file('all.pdf', 'application/pdf', 1000)])).toBeNull();
    expect(pagesProblem([file('notes.txt', 'text/plain', 10)])).toContain('notes.txt');
    expect(pagesProblem([file('a.pdf', 'application/pdf', MAXIMUM_PAGES_BYTES), file('b.pdf', 'application/pdf', 1)])).toContain('at most 100 MB');
  });

  it('moves a page one place and never past either end', () => {
    expect(moved([1, 2, 3], 1, -1)).toEqual([2, 1, 3]);
    expect(moved([1, 2, 3], 1, 1)).toEqual([1, 3, 2]);
    expect(moved([1, 2, 3], 0, -1)).toEqual([1, 2, 3]);
  });

  it('counts only the highest marks where a part says attempt any', () => {
    expect(checkedTotal([
      { part: 'A', partAttemptCount: null, marks: 4 }, { part: 'B', partAttemptCount: 2, marks: 10 },
      { part: 'B', partAttemptCount: 2, marks: 3 }, { part: 'B', partAttemptCount: 2, marks: 7 },
    ])).toBe(21);
  });
});

const book = (overrides: Partial<Submission> = {}): Submission => ({
  id: 3, number: 'SUB-2026-00003', status: 'draft', rollNumber: '482915', subjectCode: 'CIT-214', subjectName: 'Computer Applications', examinationName: 'DAE Annual 2026',
  paperType: 'A', frontPageId: 1, frontPageNumber: 'FP-2026-00001', questionPaper: { id: 2, number: 'QP-2026-00002', status: 'ready', questions: 8, totalMarks: 60, toCheck: 0 },
  pages: [
    { id: 11, pageNumber: 2, fileName: 'pages.pdf', filePage: 1, uploadedAt: '2026-12-30T08:00:00Z' },
    { id: 12, pageNumber: 3, fileName: 'pages.pdf', filePage: 2, uploadedAt: '2026-12-30T08:00:00Z' },
  ],
  runs: 0, aiEngine: null, aiError: null, sentAt: null, evaluatedAt: null, finalMarks: null, maximumMarks: null, createdAt: '2026-12-30T08:00:00Z', createdBy: 'Exam Admin',
  canEdit: true, canSend: true, sendBlocker: null, aiConfigured: true, rowVersion: 'AAAA', ...overrides,
});

describe('CheckingPagesStep', () => {
  async function show(b: Submission) {
    const calls: { name: string; args: unknown[] }[] = [];
    const record = (name: string) => (...args: unknown[]) => { calls.push({ name, args }); return of(b); };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { can: () => true } },
        { provide: CheckingApi, useValue: { pageImage: () => of(new Blob()), orderPages: record('order'), deletePage: record('delete'), addPages: record('add'), send: record('send') } },
      ],
    });
    const fixture = TestBed.createComponent(CheckingPagesStep);
    fixture.componentRef.setInput('book', b);
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, calls, host: fixture.nativeElement as HTMLElement };
  }

  it('shows the pages in order from page 2 and reorders them', async () => {
    const view = await show(book());
    expect([...view.host.querySelectorAll('.thumb .label')].map(l => l.textContent!.trim())).toEqual(['Page 2', 'Page 3']);
    view.host.querySelector<HTMLButtonElement>('button[aria-label="Move page 2 right"]')!.click();
    expect(view.calls).toEqual([{ name: 'order', args: [3, [12, 11], 'AAAA'] }]);
  });

  it('says why an answer book cannot be sent yet', async () => {
    const view = await show(book({ canSend: false, sendBlocker: 'Upload and confirm the question paper of CIT-214 first (step 2).', questionPaper: null }));
    const send = [...view.host.querySelectorAll<HTMLButtonElement>('button')].find(b => b.textContent!.includes('Send to AI Checking'))!;
    expect(send.disabled).toBe(true);
    expect(view.host.textContent).toContain('question paper of CIT-214 first');
  });

  it('shows a sent answer book as ready for AI checking while the server has no AI key', async () => {
    const view = await show(book({ status: 'queued', aiConfigured: false, canEdit: true, canSend: false }));
    expect(view.host.textContent).toContain('Ready for AI checking');
    expect(view.host.textContent).toContain('no API key');
    expect([...view.host.querySelectorAll('button')].some(b => b.textContent!.includes('Send to AI Checking'))).toBe(false);
  });

  it('locks the pages once they are with the AI', async () => {
    const view = await show(book({ status: 'evaluating', canEdit: false, canSend: false }));
    expect(view.host.querySelector('input[type=file]')).toBeNull();
    expect(view.host.querySelector('button[aria-label^="Remove page"]')).toBeNull();
    expect(view.host.textContent).toContain('The AI is reading and marking');
  });
});

const sheet = (overrides: Partial<SubmissionMarking> = {}): SubmissionMarking => ({
  id: 3, number: 'SUB-2026-00003', status: 'marked', subjectCode: 'CIT-214', subjectName: null, paperNumber: 'QP-2026-00002', instructions: null,
  basis: 'Marked by the AI from the questions of the paper only.', aiEngine: 'Claude', pages: [{ id: 11, pageNumber: 2 }], aiTotal: 3, checkedTotal: null,
  maximumMarks: 10, toCheck: 2, decisions: [], finalMarks: null, approvedAt: null, approvedBy: null, canCheck: true, canApprove: false, approvalBlocker: null, rowVersion: 'AAAA',
  questions: [
    { questionId: 1, sequence: 1, part: 'A', partAttemptCount: null, number: '1', text: 'Define a vector.', maximumMarks: 5, checked: null,
      ai: { run: 1, answered: true, marks: 3, maximumMarks: 5, transcript: 'Size and direction.', pages: [2], readingConfidence: 0.95, markingConfidence: 0.9,
        reasoning: 'Partly right.', feedback: 'Add an example.', reviewReason: 'Marked without an approved answer key.' } },
    { questionId: 2, sequence: 2, part: 'A', partAttemptCount: null, number: '2', text: 'Define a scalar.', maximumMarks: 5, checked: null,
      ai: { run: 1, answered: false, marks: 0, maximumMarks: 5, transcript: null, pages: [], readingConfidence: 1, markingConfidence: 1, reasoning: null, feedback: null, reviewReason: null } },
  ],
  ...overrides,
});

describe('CheckingMarks', () => {
  async function show(s: SubmissionMarking) {
    const saved: unknown[][] = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: CheckingApi, useValue: { marking: () => of(s), pageImage: () => of(new Blob()), saveMarks: (...args: unknown[]) => { saved.push(args); return of(s); } } },
      ],
    });
    const fixture = TestBed.createComponent(CheckingMarks);
    fixture.componentRef.setInput('id', s.id);
    await fixture.whenStable();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    const button = (text: string) => [...host.querySelectorAll<HTMLButtonElement>('button')].find(b => b.textContent!.includes(text))!;
    return { fixture, host, saved, button };
  }

  it('starts each mark at the AI recommendation and says it was marked without a key', async () => {
    const view = await show(sheet());
    expect([...view.host.querySelectorAll<HTMLInputElement>('input[type=number]')].map(i => i.value)).toEqual(['3', '0']);
    expect(view.host.textContent).toContain('without an approved answer key');
    expect(view.host.textContent).not.toContain('482915');
  });

  it('needs a reason for a mark that differs from the AI', async () => {
    const view = await show(sheet());
    const mark = view.host.querySelector<HTMLInputElement>('input[type=number]')!;
    mark.value = '2';
    mark.dispatchEvent(new Event('input'));
    view.button('Save checked marks').click();
    view.fixture.detectChanges();
    expect(view.saved).toHaveLength(0);
    expect(view.host.textContent).toContain("say why the mark differs from the AI's 3");
    const reason = view.host.querySelector<HTMLInputElement>('.reason input')!;
    reason.value = 'The definition is incomplete.';
    reason.dispatchEvent(new Event('input'));
    view.button('Save checked marks').click();
    expect(view.saved).toHaveLength(1);
    expect(view.saved[0][1]).toEqual([{ questionId: 1, marks: 2, reason: 'The definition is incomplete.' }, { questionId: 2, marks: 0, reason: null }]);
  });

  it('offers approval only to a Super Admin who may decide', async () => {
    const view = await show(sheet({ status: 'awaitingApproval', canCheck: false, canApprove: false, approvalBlocker: 'You worked on this answer book, so another Super Admin must approve it.' }));
    expect(view.button('Approve final marks')).toBeUndefined();
    expect(view.host.textContent).toContain('another Super Admin');
  });
});
