import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { FrontPage, FrontPageField } from '../../core/api/front-page.models';
import { FrontPagesApi } from '../../core/api/front-page.services';
import { CheckingApi } from '../../core/api/checking.services';
import { AuthService } from '../../core/auth/auth.service';
import { FRONT_PAGE_FIELDS } from './front-page-ui';
import { FrontPageReview } from './front-page-review';
import { MAXIMUM_FRONT_PAGE_BYTES, frontPageProblem } from './front-page-scan';

const file = (name: string, type: string, size: number) => ({ name, type, size }) as File;

describe('front-page upload checks', () => {
  it('accepts JPG, JPEG and PNG images up to 15 MB', () => {
    expect(frontPageProblem(file('front.jpg', 'image/jpeg', 1000))).toBeNull();
    expect(frontPageProblem(file('FRONT.JPEG', '', 1000))).toBeNull();
    expect(frontPageProblem(file('front.png', 'image/png', MAXIMUM_FRONT_PAGE_BYTES))).toBeNull();
  });

  it('refuses PDFs, empty files and images over 15 MB before sending them', () => {
    expect(frontPageProblem(file('front.pdf', 'application/pdf', 1000))).toContain('JPG, JPEG or PNG');
    expect(frontPageProblem(file('front.jpg', 'image/jpeg', 0))).toContain('empty');
    expect(frontPageProblem(file('front.png', 'image/png', MAXIMUM_FRONT_PAGE_BYTES + 1))).toContain('at most 15 MB');
  });

  it('labels every printed box on the PBTE front page', () => {
    expect(Object.keys(FRONT_PAGE_FIELDS)).toHaveLength(13);
    expect(FRONT_PAGE_FIELDS.candidateName.hint).toContain('official record');
  });
});

const field = (name: FrontPageField['field'], state: FrontPageField['state'], extracted: string | null, confidence = 0.95): FrontPageField =>
  ({ field: name, extractedValue: extracted, confidence, state, evidence: null, value: null, corrected: false, checked: false });

const frontPage = (overrides: Partial<FrontPage> = {}): FrontPage => ({
  id: 5, number: 'FP-2026-00005', status: 'review', fileName: 'front.jpg', contentType: 'image/jpeg', sizeBytes: 1000, engine: 'Tesseract',
  readError: null, readMilliseconds: 900, sameRollAndSubjectAccepted: false, uploadedAt: '2026-12-30T08:00:00Z', uploadedBy: 'Exam Admin',
  savedAt: null, savedBy: null, cancelledAt: null, cancelledBy: null, cancelReason: null, canChange: true, rowVersion: 'AAAA',
  fields: [
    field('barcode', 'read', '123456789'), field('serialNumber', 'read', '123456789'),
    field('rollNumber', 'unclear', '402117', 0.6), field('candidateName', 'missing', null, 0),
    field('paperType', 'read', 'A'), field('candidateSignature', 'read', 'Present'),
  ],
  ...overrides,
});

describe('FrontPageReview', () => {
  async function show(page: FrontPage, save: (...args: unknown[]) => unknown = () => of({ ...page, status: 'saved', canChange: false }), embedded = false,
    start: () => unknown = () => of({ id: 21, number: 'SUB-2026-00021' })) {
    const saved: unknown[][] = [];
    const confirmed: unknown[][] = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { can: () => true } },
        { provide: CheckingApi, useValue: { confirmFrontPage: (...args: unknown[]) => { confirmed.push(args); return of({ id: 9, number: 'SUB-2026-00009', rollNumber: '402117' }); },
          start, submissionOf: () => of({ id: 30, number: 'SUB-2026-00030' }) } },
        { provide: FrontPagesApi, useValue: { get: () => of(page), image: () => of(new Blob()), save: (...args: unknown[]) => { saved.push(args); return save(...args); } } },
      ],
    });
    const fixture = TestBed.createComponent(FrontPageReview);
    fixture.componentRef.setInput('id', page.id);
    fixture.componentRef.setInput('embedded', embedded);
    await fixture.whenStable();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return {
      fixture, host, saved, confirmed, text: () => host.textContent!,
      submit: async () => { host.querySelector<HTMLButtonElement>('button[type=submit]')!.click(); await fixture.whenStable(); fixture.detectChanges(); },
      check: async () => { host.querySelector<HTMLInputElement>('mat-checkbox input')!.click(); await fixture.whenStable(); fixture.detectChanges(); },
    };
  }

  it('highlights unclear and missing values and never fills in the name', async () => {
    const view = await show(frontPage());
    expect(view.host.querySelectorAll('.field.unclear')).toHaveLength(1);
    expect(view.host.querySelectorAll('.field.missing')).toHaveLength(1);
    expect(view.text()).toContain('1 unclear value still to check.');
    expect(view.host.querySelector<HTMLInputElement>('#fp-candidateName')!.value).toBe('');
  });

  it('will not save an unclear value until a person ticks it as checked', async () => {
    const view = await show(frontPage());
    await view.submit();
    expect(view.saved).toHaveLength(0);
    expect(view.text()).toContain('Tick the unclear value');
    await view.check();
    await view.submit();
    expect(view.saved).toHaveLength(1);
    const body = view.saved[0][1] as { fields: { field: string; value: string | null; checked: boolean }[] };
    expect(body.fields.find(f => f.field === 'rollNumber')).toEqual({ field: 'rollNumber', value: '402117', checked: true });
    expect(body.fields.find(f => f.field === 'candidateName')!.value).toBeNull();
  });

  it('offers "different examination" when the roll number and subject were saved before', async () => {
    const conflict = new HttpErrorResponse({ status: 409, error: { title: 'Roll number 402117 already has a saved front page for ENG-112. If this is a different examination, tick Different examination and save again.' } });
    const view = await show(frontPage({ fields: [field('barcode', 'read', '1234'), field('rollNumber', 'read', '402117')] }), () => throwError(() => conflict));
    await view.submit();
    expect(view.text()).toContain('This is a different examination');
  });

  it('offers the Checked tick when the server asks a person to confirm a date after today', async () => {
    const asked = new HttpErrorResponse({ status: 400, error: { title: 'Please correct the highlighted fields.', errors: { examDate: ['This date is after today. Check it against the image and tick Checked, or correct it.'] } } });
    const view = await show(frontPage({ fields: [field('barcode', 'read', '1234'), field('rollNumber', 'read', '402117'), field('examDate', 'read', '2027-05-15')] }), () => throwError(() => asked));
    expect(view.host.querySelectorAll('mat-checkbox')).toHaveLength(0);
    await view.submit();
    expect(view.host.querySelectorAll('mat-checkbox')).toHaveLength(1);
    expect(view.text()).toContain('This date is after today.');
  });

  it('in the checking flow, confirming opens the answer book instead of only saving the front page', async () => {
    const view = await show(frontPage({ fields: [field('barcode', 'read', '1234'), field('rollNumber', 'read', '402117')] }), undefined, true);
    const opened: unknown[] = [];
    view.fixture.componentInstance.confirmed.subscribe(b => opened.push(b));
    expect(view.text()).toContain('Confirm and continue');
    await view.submit();
    expect(view.saved).toHaveLength(0);
    expect(view.confirmed).toHaveLength(1);
    expect(opened).toEqual([expect.objectContaining({ number: 'SUB-2026-00009' })]);
  });

  it('shows a saved front page read-only', async () => {
    const view = await show(frontPage({ status: 'saved', canChange: false, savedAt: '2026-12-30T08:05:00Z', savedBy: 'Exam Admin' }));
    expect(view.host.querySelector('button[type=submit]')).toBeNull();
    expect(view.text()).toContain('stored and locked');
    expect(view.host.querySelector<HTMLInputElement>('#fp-rollNumber')!.disabled).toBe(true);
  });

  const savedPage = () => frontPage({ status: 'saved', canChange: false, savedAt: '2026-12-30T08:05:00Z', savedBy: 'Exam Admin' });
  const continueButton = (host: HTMLElement) => [...host.querySelectorAll('button')].find(b => b.textContent!.includes('Continue to answer checking'));

  it('continues a saved front page to answer checking', async () => {
    const view = await show(savedPage());
    const router = TestBed.inject(Router);
    const go = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    continueButton(view.host)!.click();
    await view.fixture.whenStable();
    expect(go).toHaveBeenCalledWith(['/checking', 21]);
  });

  it('opens the answer book already open for a saved front page', async () => {
    const view = await show(savedPage(), undefined, false, () => throwError(() => new HttpErrorResponse({ status: 409, error: { title: 'FP-2026-00001 already has an open answer book.' } })));
    const go = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    continueButton(view.host)!.click();
    await view.fixture.whenStable();
    expect(go).toHaveBeenCalledWith(['/checking', 30]);
  });

  it('does not offer to continue a front page that is still in review', async () => {
    const view = await show(frontPage());
    expect(continueButton(view.host)).toBeUndefined();
  });
});
