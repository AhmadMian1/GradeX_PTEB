import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AnswerBook, AnswerBookPage, ApprovalChecklist, BookException, CoverFieldValue } from '../../core/api/scanning.models';
import { AnswerBooksApi } from '../../core/api/scanning.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permission, Permissions } from '../../core/auth/permissions';
import { MAXIMUM_BOOK_BYTES, scanProblem, uploadGroups } from './scan-uploader';
import { BookApproval } from './book-approval';
import { filterPages } from './book-pages';
import { CoverReview } from './book-review';
import { BookContext } from './book-shell';
import { canSettle } from './exceptions';
import { BOOK_STATUSES, PERSON_CLASSIFICATIONS, fixTab, isOpen } from './scan-ui';

const file = (name: string, type: string, size: number) => ({ name, type, size }) as File;

describe('answer book upload checks', () => {
  it('accepts PDF, JPG and PNG scans up to 50 MB', () => {
    expect(scanProblem(file('book-0001.pdf', 'application/pdf', 1000))).toBeNull();
    expect(scanProblem(file('page.JPG', '', 1000))).toBeNull();
    expect(scanProblem(file('page.png', 'image/png', MAXIMUM_BOOK_BYTES))).toBeNull();
  });

  it('refuses other formats, empty files and books over 50 MB before sending them', () => {
    expect(scanProblem(file('book.docx', 'application/msword', 1000))).toContain('PDF, JPG or PNG');
    expect(scanProblem(file('book.pdf', 'application/pdf', 0))).toContain('empty');
    expect(scanProblem(file('book.pdf', 'application/pdf', MAXIMUM_BOOK_BYTES + 1))).toContain('at most 50 MB');
  });

  it('sends many files in requests the server accepts', () => {
    const big = Array.from({ length: 12 }, (_, i) => file(`b${i}.pdf`, 'application/pdf', 40 * 1024 * 1024));
    const groups = uploadGroups(big);
    expect(groups.flat()).toHaveLength(12);
    expect(groups.every(g => g.reduce((s, f) => s + f.size, 0) <= 280 * 1024 * 1024)).toBe(true);
    expect(uploadGroups(Array.from({ length: 120 }, (_, i) => file(`p${i}.jpg`, 'image/jpeg', 1000))).map(g => g.length)).toEqual([50, 50, 20]);
  });
});

describe('scanning rules on screen', () => {
  it('names every answer book status', () => {
    expect(Object.keys(BOOK_STATUSES)).toHaveLength(14);
    expect(BOOK_STATUSES.awaitingAnswerPages.label).toBe('Waiting for answer pages');
    expect(BOOK_STATUSES.readyForEvaluation.label).toBe('Ready for AI evaluation');
  });

  it('stops work on approved, handed-over and rejected books', () => {
    expect(isOpen('verified')).toBe(true);
    expect(isOpen('exception')).toBe(true);
    expect(['approved', 'readyForEvaluation', 'rejected'].some(s => isOpen(s as never))).toBe(false);
  });

  it('sends each exception to the screen where it is fixed', () => {
    expect(fixTab('barcodeNotInInventory')).toBe('first-page');
    expect(fixTab('lowConfidence')).toBe('first-page');
    expect(fixTab('duplicatePage')).toBe('pages');
    expect(fixTab('pageFromOtherBook')).toBe('pages');
    expect(fixTab('pageBarcodeUnreadable')).toBe('pages');
    expect(fixTab('paperMismatch')).toBe('verification');
    expect(fixTab('processingFailed')).toBe('overview');
  });

  it('never lets a person record a page as rotated or uncertain', () => {
    expect(PERSON_CLASSIFICATIONS).not.toContain('rotated');
    expect(PERSON_CLASSIFICATIONS).not.toContain('uncertain');
    expect(PERSON_CLASSIFICATIONS).toContain('blank');
  });

  it('lists pages to review: not accounted for, or with an open anomaly', () => {
    const page = (id: number, extra: Partial<AnswerBookPage>) => ({ id, classification: 'written', isAccountedFor: true, anomalies: [], ...extra }) as unknown as AnswerBookPage;
    const pages = [
      page(1, {}), page(2, { classification: 'blank' }), page(3, { classification: 'uncertain', isAccountedFor: false }),
      page(4, { anomalies: [{ status: 'open' }] as never }), page(5, { anomalies: [{ status: 'resolved' }] as never }),
    ];
    expect(filterPages(pages, 'review').map(p => p.id)).toEqual([3, 4]);
    expect(filterPages(pages, 'blank').map(p => p.id)).toEqual([2]);
    expect(filterPages(pages, 'all')).toHaveLength(5);
  });

  it('lets only authorised people accept a critical exception', () => {
    const e = (extra: Partial<BookException>) => ({ status: 'open', canAccept: true, severity: 'warning', ...extra }) as BookException;
    const holding = (...held: Permission[]) => (...p: Permission[]) => p.some(x => held.includes(x));
    const operator = holding(Permissions.answerBooksResolveExceptions);
    const admin = holding(Permissions.answerBooksResolveExceptions, Permissions.answerBooksResolveCritical);
    expect(canSettle(e({}), operator)).toBe(true);
    expect(canSettle(e({ severity: 'critical' }), operator)).toBe(false);
    expect(canSettle(e({ severity: 'critical' }), admin)).toBe(true);
    expect(canSettle(e({ canAccept: false }), admin)).toBe(false);
    expect(canSettle(e({ status: 'resolved' }), admin)).toBe(false);
  });
});

const field = (f: CoverFieldValue['field'], value: string | null, extra: Partial<CoverFieldValue> = {}): CoverFieldValue => ({
  field: f, label: f, value, extractedValue: value, confidence: 0.95, evidence: null, hasImage: false, isConfirmed: false, needsReview: false, isRequired: true, ...extra,
});
const book = (extra: Partial<AnswerBook> = {}) => ({
  id: 5, code: 'AB-2026-000005', status: 'coverVerificationPending', rowVersion: 'AA', isProcessing: false,
  coverFields: [field('barcodeSerial', '123456789'), field('rollNumber', '241056'), field('technology', 'Civl', { confidence: 0.49, needsReview: true })], ...extra,
}) as AnswerBook;

function context(b: AnswerBook, workable = true) {
  return { id: signal(b.id), version: signal(0), current: signal(b), workable: signal(workable), canManage: true, refresh: vi.fn() };
}

describe('CoverReview', () => {
  async function show(b: AnswerBook) {
    const saved: unknown[][] = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: BookContext, useValue: context(b) },
        { provide: AnswerBooksApi, useValue: { coverImage: () => of(new Blob()), saveCover: (...args: unknown[]) => { saved.push(args); return of(undefined); } } },
      ],
    });
    const fixture = TestBed.createComponent(CoverReview);
    await fixture.whenStable();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return {
      fixture, host, saved, text: () => host.textContent!,
      input: (index: number) => host.querySelectorAll<HTMLInputElement>('input[matinput]')[index],
      submit: async () => { host.querySelector<HTMLButtonElement>('button[type=submit]')!.click(); await fixture.whenStable(); fixture.detectChanges(); },
    };
  }

  it('keeps the barcode out of the cover form and flags low confidence', async () => {
    const view = await show(book());
    expect(view.text()).not.toContain('barcodeSerial');
    expect(view.text()).toContain('Low confidence, 49%');
    expect(view.text()).toContain('1 value needs checking.');
    expect(view.host.querySelectorAll('.row.flag')).toHaveLength(1);
  });

  it('asks for a reason before saving a changed value', async () => {
    const view = await show(book());
    const technology = view.input(1);
    technology.value = 'Civil';
    technology.dispatchEvent(new Event('input'));
    await view.submit();
    expect(view.saved).toHaveLength(0);
    expect(view.text()).toContain('Say why the value was changed from what was read.');
  });

  it('saves confirmations without a reason', async () => {
    const view = await show(book());
    view.host.querySelector<HTMLButtonElement>('button[type=button]')!.click(); // Mark all as checked
    await view.submit();
    const [id, fields, reason, rowVersion] = view.saved[0] as [number, { field: string; isConfirmed: boolean }[], string | null, string];
    expect([id, reason, rowVersion]).toEqual([5, null, 'AA']);
    expect(fields.map(f => f.field)).toEqual(['rollNumber', 'technology']);
    expect(fields.every(f => f.isConfirmed)).toBe(true);
  });
});

describe('BookApproval', () => {
  const checklist = (extra: Partial<ApprovalChecklist> = {}): ApprovalChecklist => ({
    answerBookId: 5, code: 'AB-2026-000005', status: 'verified', allPassed: true, isMaker: false, canApprove: true, blocker: null,
    evaluationPackageReady: true, packageProblem: null,
    items: Array.from({ length: 12 }, (_, i) => ({ number: i + 1, title: `Check ${i + 1}`, passed: true, detail: 'Fine.' })), ...extra,
  });

  async function show(c: ApprovalChecklist, permissions: Permission[] = [Permissions.answerBooksApprove]) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: BookContext, useValue: context(book({ status: 'verified' })) },
        { provide: AuthService, useValue: { can: (...p: Permission[]) => p.some(x => permissions.includes(x)) } },
        { provide: AnswerBooksApi, useValue: { checklist: () => of(c) } },
      ],
    });
    const fixture = TestBed.createComponent(BookApproval);
    await fixture.whenStable();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return { host, approve: () => [...host.querySelectorAll('button')].find(b => b.textContent!.includes('Approve for evaluation')) };
  }

  it('shows the twelve checks and lets a second person approve', async () => {
    const view = await show(checklist());
    expect(view.host.querySelectorAll('.items li')).toHaveLength(12);
    expect(view.host.textContent).toContain('12 of 12 passed');
    expect(view.approve()!.disabled).toBe(false);
  });

  it('never lets someone who worked on the book approve it', async () => {
    const view = await show(checklist({ isMaker: true, canApprove: false }));
    expect(view.host.textContent).toContain('someone else must approve or reject it');
    expect(view.approve()!.disabled).toBe(true);
  });

  it('shows no decision buttons without the approval permission', async () => {
    const view = await show(checklist(), [Permissions.scanningView]);
    expect(view.approve()).toBeUndefined();
  });
});
