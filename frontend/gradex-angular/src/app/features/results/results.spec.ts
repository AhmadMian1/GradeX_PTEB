import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { CandidateResultListItem, ResultBatch, ResultException } from '../../core/api/result.models';
import { ResultsApi } from '../../core/api/result.services';
import { AuthService } from '../../core/auth/auth.service';
import { ResultBatchDetail } from './result-batch-detail';

const batch = (extra: Partial<ResultBatch> = {}): ResultBatch => ({
  id: 3, number: 'RES-2026-00003', examinationId: 1, examinationCode: 'ANN-2026', examinationName: 'Annual 2026', session: '2026', technologyId: null, technology: null,
  status: 'draft', candidates: 2, completed: 1, pending: 1, exceptions: 1, totalObtained: 9, totalMaximum: 20, validationPassed: false, validatedAt: '2026-12-26T08:00:00Z',
  validatedBy: 'Exam Admin', checks: [{ key: 'subjectMarks', label: 'Every registered subject has approved marks', records: 2, failed: 1 }],
  exceptionsByCategory: { missingSubjectMarks: 1 }, compiledAt: '2026-12-26T08:00:00Z', compiledBy: 'Exam Admin', discardReason: null,
  ruleNote: 'Provisional: marks and percentage only.', rowVersion: 'AAA=', ...extra,
});
const candidate: CandidateResultListItem = {
  id: 11, registrationId: 5, rollNumber: '241056', candidate: 'SAMPLE FOR TESTING', technology: 'Electrical', status: 'complete', subjects: 1, approvedSubjects: 1,
  obtainedMarks: 9, maximumMarks: 10, percentage: 90,
};
const exception: ResultException = { id: 1, check: 'subjectMarks', category: 'missingSubjectMarks', candidateResultId: 12, rollNumber: '241057', subjectCode: 'ENG-112', message: 'No answer book.' };

describe('ResultBatchDetail', () => {
  async function show(b: ResultBatch, query: Record<string, string> = {}, canCompile = true) {
    const calls: string[] = [];
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { can: () => canCompile } }, {
        provide: ResultsApi, useValue: {
          batch: () => of(b),
          candidates: () => { calls.push('candidates'); return of({ items: [candidate], page: 1, pageSize: 10, totalCount: 1 }); },
          exceptions: () => { calls.push('exceptions'); return of({ items: [exception], page: 1, pageSize: 10, totalCount: 1 }); },
        },
      }],
    });
    if (Object.keys(query).length) await TestBed.inject((await import('@angular/router')).Router).navigate([], { queryParams: query });
    const fixture = TestBed.createComponent(ResultBatchDetail);
    fixture.componentRef.setInput('id', 3);
    await fixture.whenStable();
    fixture.detectChanges();
    return { host: fixture.nativeElement as HTMLElement, calls };
  }

  it('shows the provisional note, the checks and the candidates, and asks only for the visible list', async () => {
    const view = await show(batch());
    const text = view.host.textContent!;
    expect(text).toContain('Provisional: marks and percentage only.');
    expect(text).toContain('Every registered subject has approved marks');
    expect(text).toContain('Some checks failed');
    expect(text).toContain('241056');
    expect(text).toContain('90.00%');
    expect(view.calls).toEqual(['candidates']);
  });

  it('lists the exceptions with their category', async () => {
    const view = await show(batch(), { view: 'exceptions' });
    expect(view.host.textContent).toContain('Missing subject marks');
    expect(view.host.textContent).toContain('No answer book.');
    expect(view.calls).toEqual(['exceptions']);
  });

  it('offers no actions on a discarded batch, and none without the compile permission', async () => {
    const discarded = await show(batch({ status: 'discarded', discardReason: 'Wrong technology.' }));
    expect(discarded.host.textContent).toContain('This batch was discarded: Wrong technology.');
    expect(discarded.host.textContent).not.toContain('Recompile');
    TestBed.resetTestingModule();
    const viewer = await show(batch(), {}, false);
    expect(viewer.host.textContent).not.toContain('Export CSV');
  });
});
