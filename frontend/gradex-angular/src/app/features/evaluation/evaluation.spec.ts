import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AnswerReading, EvaluationReport, MarkInput, MarkingDetail, MarkingQuestion, Recommendation } from '../../core/api/evaluation.models';
import { EvaluationsApi, MarkingApi } from '../../core/api/evaluation.services';
import { AuthService } from '../../core/auth/auth.service';
import { AnswerMappingPage, textParts } from './answer-mapping';
import { EvaluationReportView } from './evaluation-report';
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

});

describe('MarkingScreen', () => {
  async function show(extra: Partial<MarkingDetail> = {}) {
    const saved: [number, number, MarkInput][] = [];
    const detail: MarkingDetail = {
      answerBookId: 7, code: 'AB-2026-000007', subjectCode: 'ET-101', subjectName: 'Basics', paperType: 'A', status: 'inProgress', canMark: true, blocker: null, canApprove: true, approvalBlocker: null, stage: 'underReview', notice: null,
      recommendedTotal: 3, currentTotal: 0, maximumMarks: 4, comment: null, submittedAt: null, reviewer: 'control', decidedBy: null, problems: [], checksAcceptedBy: null, checksNote: null, lastRejection: null,
      rubricInstructions: null, questions: [question(1), question(2)],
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
    expect(view.host.textContent).toContain('Say why the mark differs from the recommended 1.5.');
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

  it('lets a book be approved only when every question is checked, and sent back at any time', async () => {
    const button = (host: HTMLElement, text: string) => [...host.querySelectorAll('button')].find(b => b.textContent!.includes(text))!;
    const submit = (host: HTMLElement) => button(host, 'Approve marks');
    expect(button((await show({ questions: [question(1), question(2)] })).host, 'Send back').disabled).toBe(false);
    TestBed.resetTestingModule();
    expect(submit((await show({ questions: [question(1, { mark }), question(2)] })).host).disabled).toBe(true);
    TestBed.resetTestingModule();
    expect(submit((await show({ questions: [question(1, { mark }), question(2, { mark })] })).host).disabled).toBe(false);
  });

  it('shows approved marks without a way to change them', async () => {
    const view = await show({ status: 'submitted', stage: 'approved', canMark: false, canApprove: false, decidedBy: 'admin', currentTotal: 2, submittedAt: '2026-12-19T09:00:00Z', questions: [question(1, { mark }), question(2, { mark })] });
    expect(view.host.querySelector('button[type=submit]')).toBeNull();
    expect(view.host.querySelector<HTMLInputElement>('input[type=number]')!.disabled).toBe(true);
    expect(view.host.textContent).toContain('Checked by control, approved by admin');
    expect(view.host.textContent).not.toContain('Send back');
  });

  it('explains why someone may not decide on a book they worked on', async () => {
    const view = await show({ canApprove: false, approvalBlocker: 'You checked or changed marks on this answer book, so someone else must approve its marks.' });
    expect(view.host.textContent).toContain('so someone else must approve its marks');
    expect([...view.host.querySelectorAll('button')].some(b => b.textContent!.includes('Approve marks'))).toBe(false);
  });

  it('lets an Exam Admin check marks but leaves approving to a Super Admin', async () => {
    const view = await show({ canApprove: false, approvalBlocker: 'A Super Admin approves the marks once you have checked them.' });
    const texts = [...view.host.querySelectorAll('button')].map(b => b.textContent!);
    expect(texts.some(t => t.includes('Approve marks') || t.includes('Send back'))).toBe(false);
    expect(view.host.querySelector<HTMLInputElement>('input[type=number]')!.disabled).toBe(false);
    expect(view.host.textContent).toContain('A Super Admin approves the marks');
  });
});

describe('EvaluationReportView', () => {
  const report = (extra: Partial<EvaluationReport>): EvaluationReport => ({
    answerBookId: 7, code: 'AB-2026-000007', barcodeSerial: '7610001', rollNumber: '241056', candidate: 'Ali Raza', registrationNumber: 'R-1', technology: 'Electrical', examinationCode: 'E1',
    examinationName: 'Annual', subjectCode: 'ET-101', subjectName: 'Basics', paperType: 'A', examDate: null, pageCount: 7, writtenPages: 5, blankPages: 2, stage: 'awaitingApproval', error: null, answersToCheck: 0, engine: 'Claude',
    evaluatedAt: '2026-12-19T08:00:00Z', pagesSent: [2, 3], pagesWithheld: [], recommendedTotal: 1.5, totalMarks: null, maximumMarks: 2, passingMarks: null, passed: null, reviewer: null, approvedBy: null, submittedAt: null, comment: null,
    problems: [], checksAcceptedBy: null, checksNote: null, lastRejection: null,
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
    expect(text).not.toContain('Marks approved by Physical Examination Control');
  });

  it('marks an approved total as provisional, and blocks another evaluation', async () => {
    const text = await show(report({ stage: 'approved', totalMarks: 2, submittedAt: '2026-12-19T09:00:00Z' }));
    expect(text).toContain('Provisional result.');
    expect(text).not.toContain('Evaluate again');
  });
});

describe('answers as read', () => {
  it('sets apart the words the AI was unsure of and could not read', () => {
    expect(textParts('Water and [?carbon?] dioxide [unclear] used.')).toEqual([
      { text: 'Water and ', mark: null }, { text: 'carbon', mark: 'unsure' }, { text: ' dioxide ', mark: null }, { text: '[unclear]', mark: 'unclear' }, { text: ' used.', mark: null },
    ]);
    expect(textParts('Plain text')).toEqual([{ text: 'Plain text', mark: null }]);
  });

  const reading = (extra: Partial<AnswerReading>): AnswerReading => ({
    answerBookId: 7, code: 'AB-2026-000007', subjectCode: 'BIO-1', subjectName: 'Biology', paperType: 'A', stage: 'mappingReview', readingId: 3, status: 'completed',
    engine: 'Claude', error: null, completedAt: '2026-12-22T08:00:00Z', sentForMarkingAt: null, canReview: true, notice: '1 piece of writing needs a decision before the answers can be marked.',
    reliableConfidence: 0.85, questions: [{ id: 11, part: 'Part I', number: '1', text: 'Define photosynthesis.', maximumMarks: 5 }, { id: 12, part: 'Part I', number: '2', text: 'Name two products.', maximumMarks: 2 }],
    pages: [{ number: 2, readByAi: true, classification: 'written' }, { number: 3, readByAi: true, classification: 'written' }],
    answers: [
      { id: 1, sequence: 1, pages: [2], transcript: 'Plants use [?light?] to make food.', correctedTranscript: null, readingConfidence: 0.96, note: null, suggestedQuestionId: 11,
        mappingConfidence: 0.98, questionId: 11, status: 'confirmed', doubts: [], reviewedBy: null, reviewedAt: null },
      { id: 2, sequence: 2, pages: [3], transcript: 'Glucose and oxygen', correctedTranscript: null, readingConfidence: 0.9, note: null, suggestedQuestionId: 12,
        mappingConfidence: 0.64, questionId: 12, status: 'needsReview', doubts: ['The AI is not sure of the question (64%).'], reviewedBy: null, reviewedAt: null },
    ],
    history: [], ...extra,
  });
  async function show(r: AnswerReading) {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: EvaluationsApi, useValue: { reading: () => of(r), readingPage: () => of(new Blob()) } }],
    });
    const fixture = TestBed.createComponent(AnswerMappingPage);
    fixture.componentRef.setInput('id', 7);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('holds marking back while an answer waits for a decision', async () => {
    const host = await show(reading({}));
    expect(host.textContent).toContain('1 to check');
    expect(host.textContent).toContain('The AI is not sure of the question (64%).');
    expect(host.querySelector('td .unsure')?.textContent).toBe('light');
    const send = [...host.querySelectorAll('button')].find(b => b.textContent?.includes('Send for AI marking'))!;
    expect(send.disabled).toBe(true);
  });

  it('lets nobody decide once the answers were sent', async () => {
    const host = await show(reading({ canReview: false, stage: 'awaitingApproval', notice: 'These answers were sent for marking, so they can no longer be changed.' }));
    expect([...host.querySelectorAll('button')].some(b => b.textContent?.includes('Decide') || b.textContent?.includes('Send for AI marking'))).toBe(false);
    expect(host.textContent).toContain('can no longer be changed');
  });
});
