import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { EvaluationReport, MarkInput, MarkingBook, MarkingDetail, MarkingQuestion, Recommendation } from '../../core/api/evaluation.models';
import { EvaluationsApi, MarkingApi } from '../../core/api/evaluation.services';
import { AuthService } from '../../core/auth/auth.service';
import { EvaluationReportView } from './evaluation-report';
import { markingState } from './marking-list';
import { MarkingScreen, nextToMark } from './marking-screen';

const recommendation = (id: number, marks: number, extra: Partial<Recommendation> = {}): Recommendation => ({
  id, isAnswered: true, pages: [2], transcript: 'Voltage is proportional to current.', recommendedMarks: marks, readingConfidence: 0.9, mappingConfidence: 0.9, markingConfidence: 0.9,
  criteria: [{ description: 'States the law', maximumMarks: 2, marks, reason: 'The relation is stated.' }], reasoning: 'Correct idea.', feedback: 'Add the condition.', needsReview: false, reviewReason: null, ...extra,
});
const question = (id: number, extra: Partial<MarkingQuestion> = {}): MarkingQuestion => ({
  id, part: 'Part I', number: `Q${id}`, text: "State Ohm's law.", answerType: 'short', maximumMarks: 2, attemptRule: 'Attempt all', answer: null, rule: null,
  recommendation: recommendation(id * 10, 1.5), mark: null, ...extra,
});
const mark = { marks: 1, reason: null, feedback: null, counts: null, markedAt: '2026-12-19T08:00:00Z' };

describe('marking order', () => {
  it('goes to the next unmarked question, then back to one that was skipped', () => {
    const all = [question(1), question(2, { mark }), question(3)];
    expect(nextToMark(all, null)?.id).toBe(1);
    expect(nextToMark(all, 1)?.id).toBe(3);
    expect(nextToMark(all, 3)?.id).toBe(1);
    expect(nextToMark([question(1)], 1)).toBeNull();
  });

  it('tells the examiner what to do with a book', () => {
    const book = (extra: Partial<MarkingBook>) => ({ status: null, evaluation: 'completed', marked: 0, ...extra }) as MarkingBook;
    expect(markingState(book({})).label).toBe('Ready to confirm');
    expect(markingState(book({ evaluation: 'running' })).label).toBe('AI is marking');
    expect(markingState(book({ evaluation: 'failed' })).label).toBe('Mark from the pages');
    expect(markingState(book({ marked: 2 })).label).toBe('In progress');
    expect(markingState(book({ status: 'submitted' })).label).toBe('Submitted');
  });
});

describe('MarkingScreen', () => {
  async function show(extra: Partial<MarkingDetail> = {}) {
    const saved: [number, number, MarkInput][] = [];
    const detail: MarkingDetail = {
      answerBookId: 7, code: 'AB-2026-000007', subjectCode: 'ET-101', subjectName: 'Basics', paperType: 'A', status: 'inProgress', canMark: true, evaluation: 'completed', notice: null,
      recommendedTotal: 3, currentTotal: 0, maximumMarks: 4, comment: null, submittedAt: null, rubricInstructions: null, questions: [question(1), question(2)],
      pages: [{ number: 1, isCover: true, readByAi: false, classification: 'written' }, { number: 2, isCover: false, readByAi: true, classification: 'written' }], unmatched: [], ...extra,
    };
    URL.createObjectURL ??= () => 'blob:test';
    URL.revokeObjectURL ??= () => undefined;
    TestBed.configureTestingModule({
      providers: [provideRouter([]), {
        provide: MarkingApi, useValue: { get: () => of(detail), page: () => of(new Blob()), save: (...a: [number, number, MarkInput]) => { saved.push(a); return of(undefined); } },
      }],
    });
    const fixture = TestBed.createComponent(MarkingScreen);
    fixture.componentRef.setInput('id', 7);
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    const type = (selector: string, value: string) => { const el = host.querySelector<HTMLInputElement>(selector)!; el.value = value; el.dispatchEvent(new Event('input')); };
    return { host, saved, type, save: async () => { host.querySelector<HTMLButtonElement>('button[type=submit]')!.click(); await fixture.whenStable(); } };
  }

  it('confirms the AI mark in one step and moves on', async () => {
    const view = await show();
    expect(view.host.textContent).toContain('AI recommends 1.5 of 2');
    await view.save();
    expect(view.saved).toEqual([[7, 1, { marks: 1.5, reason: null, feedback: 'Add the condition.', recommendationId: 10 }]]);
    expect(view.host.querySelector('.numbers .selected')!.textContent).toContain('Q2');
  });

  it('needs a reason for a mark that differs from the AI', async () => {
    const view = await show();
    view.type('input[type=number]', '2');
    await view.save();
    expect(view.saved).toHaveLength(0);
    expect(view.host.textContent).toContain('Say why your mark differs from the recommended 1.5.');
    view.type('textarea', 'The condition is in the diagram.');
    await view.save();
    expect(view.saved[0][2]).toMatchObject({ marks: 2, reason: 'The condition is in the diagram.' });
  });

  it('refuses more marks than the question carries', async () => {
    const view = await show();
    view.type('input[type=number]', '3');
    view.type('textarea', 'Very good.');
    await view.save();
    expect(view.saved).toHaveLength(0);
  });

  it('lets a book be submitted only when every question is marked', async () => {
    const submit = (host: HTMLElement) => [...host.querySelectorAll('button')].find(b => b.textContent!.includes('Submit marks'))!;
    expect(submit((await show({ questions: [question(1, { mark }), question(2)] })).host).disabled).toBe(true);
    TestBed.resetTestingModule();
    expect(submit((await show({ questions: [question(1, { mark }), question(2, { mark })] })).host).disabled).toBe(false);
  });

  it('shows submitted marks without a way to change them', async () => {
    const view = await show({ status: 'submitted', canMark: false, currentTotal: 2, submittedAt: '2026-12-19T09:00:00Z', questions: [question(1, { mark }), question(2, { mark })] });
    expect(view.host.querySelector('button[type=submit]')).toBeNull();
    expect(view.host.querySelector<HTMLInputElement>('input[type=number]')!.disabled).toBe(true);
  });
});

describe('EvaluationReportView', () => {
  const report = (extra: Partial<EvaluationReport>): EvaluationReport => ({
    answerBookId: 7, code: 'AB-2026-000007', barcodeSerial: '7610001', rollNumber: '241056', candidate: 'Ali Raza', registrationNumber: 'R-1', technology: 'Electrical', examinationCode: 'E1',
    examinationName: 'Annual', subjectCode: 'ET-101', subjectName: 'Basics', paperType: 'A', examDate: null, pageCount: 7, writtenPages: 5, blankPages: 2, stage: 'evaluated', error: null, engine: 'Claude',
    evaluatedAt: '2026-12-19T08:00:00Z', pagesSent: [2, 3], pagesWithheld: [], recommendedTotal: 1.5, totalMarks: null, maximumMarks: 2, passingMarks: null, passed: null, examiner: null, submittedAt: null, comment: null,
    parts: [{ title: 'Part I', attemptRule: 'Attempt all', maximumMarks: 2, marks: null, questions: [{ id: 1, number: 'Q1', text: 'State the law.', maximumMarks: 2, recommendation: recommendation(10, 1.5), mark: null }] }],
    unmatched: [], ...extra,
  });
  async function show(r: EvaluationReport) {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { can: () => true } }, { provide: EvaluationsApi, useValue: { report: () => of(r) } }],
    });
    const fixture = TestBed.createComponent(EvaluationReportView);
    fixture.componentRef.setInput('bookId', 7);
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).textContent!;
  }

  it('never presents AI recommendations as marks', async () => {
    const text = await show(report({}));
    expect(text).toContain('These are AI recommendations only.');
    expect(text).not.toContain('Marks confirmed by the examiner');
  });

  it('marks a confirmed total as provisional, and blocks another evaluation', async () => {
    const text = await show(report({ stage: 'submitted', totalMarks: 2, submittedAt: '2026-12-19T09:00:00Z' }));
    expect(text).toContain('Provisional result.');
    expect(text).not.toContain('Evaluate again');
  });
});
