import { DatePipe, DecimalPipe, PercentPipe, TitleCasePipe } from '@angular/common';
import { Component, OnDestroy, computed, effect, inject, input, numberAttribute, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { catchError, finalize, throwError } from 'rxjs';
import { Submission } from '../../core/api/checking.models';
import { CheckingApi } from '../../core/api/checking.services';
import { FrontPage, FrontPageField, FrontPageFieldName } from '../../core/api/front-page.models';
import { FrontPagesApi } from '../../core/api/front-page.services';
import { Permissions } from '../../core/auth/permissions';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError, showErrorsOn } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { PageViewer } from '../../shared/page-viewer';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { FIELD_GROUPS, FIELD_STATES, FRONT_PAGE_FIELDS, FieldInfo, FrontPageStatusChip } from './front-page-ui';

/** The value a person would keep: the saved value, or else what was read. */
const startValue = (f: FrontPageField) => f.value ?? f.extractedValue ?? '';
const same = (a: string | null | undefined, b: string | null | undefined) => (a ?? '').trim().toUpperCase() === (b ?? '').trim().toUpperCase();

/** Steps 2 and 3: the image beside the values read from it; correct, check and confirm, or cancel and upload again. */
@Component({
  selector: 'gx-front-page-review',
  imports: [PageHeader, PageViewer, StateMessage, StatusChip, FrontPageStatusChip, ReactiveFormsModule, RouterLink, DatePipe, DecimalPipe, PercentPipe, TitleCasePipe,
    MatButtonModule, MatCheckbox, MatFormFieldModule, MatIcon, MatInputModule, MatProgressBar, MatSelectModule],
  templateUrl: './front-page-review.html',
  styleUrl: './front-page-review.scss',
})
export class FrontPageReview implements OnDestroy {
  private readonly api = inject(FrontPagesApi);
  private readonly router = inject(Router);
  private readonly notify = inject(NotificationService);
  private readonly forms = inject(FormDialogs);
  private readonly breadcrumb = inject(BreadcrumbService);
  private readonly auth = inject(AuthService);
  readonly id = input.required({ transform: numberAttribute });
  /** Step 1 of the checking flow: confirming saves the front page and opens its answer book, which is handed to the parent. */
  readonly embedded = input(false);
  readonly confirmed = output<Submission>();
  /** Embedded only: the person cancelled this front page to upload it again. */
  readonly restart = output<void>();
  private readonly checking = inject(CheckingApi);

  protected readonly groups = FIELD_GROUPS;
  protected readonly info = FRONT_PAGE_FIELDS;
  protected readonly states = FIELD_STATES;
  protected readonly page = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly errorText = computed(() => this.page.error() ? ApiError.from(this.page.error()).message : null);
  protected readonly image = computed(() => { const id = this.id(); return () => this.api.image(id); });
  protected readonly canScan = this.auth.can(Permissions.frontPagesScan);
  protected readonly canCheck = this.auth.can(Permissions.checkingUpload);
  protected readonly starting = signal(false);

  protected readonly form = new FormGroup<Record<string, FormControl<string>>>({});
  protected readonly checks = signal<Partial<Record<FrontPageFieldName, boolean>>>({});
  /** Set when the server finds a saved front page with the same roll number and subject. */
  protected readonly sameRollConflict = signal<string | null>(null);
  protected readonly differentExamination = signal(false);
  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** Details the server asked a person to confirm against the image, such as a date after today. */
  protected readonly confirmAsked = signal<ReadonlySet<FrontPageFieldName>>(new Set());
  /** Bumped on every edit, so the counts below follow the form. */
  private readonly edits = signal(0);

  protected readonly toCheck = computed(() => {
    this.edits();
    const p = this.page.value();
    return p ? p.fields.filter(f => this.needsCheck(f) && !this.checks()[f.field]).length : 0;
  });

  constructor() {
    effect(() => {
      const p = this.page.value();
      if (!this.embedded()) this.breadcrumb.current.set(p ? p.number : null);
      if (p) this.fill(p);
    });
    this.form.valueChanges.subscribe(() => this.edits.update(n => n + 1));
  }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected fieldsIn(p: FrontPage, group: FieldInfo['group']): FrontPageField[] {
    return p.fields.filter(f => this.info[f.field]?.group === group);
  }
  protected control(field: FrontPageFieldName): FormControl<string> { return this.form.controls[field]; }
  /** An unclear value kept as it was read must be ticked as checked against the page. */
  protected needsCheck(f: FrontPageField): boolean {
    return f.state === 'unclear' && !!f.extractedValue && same(this.form.controls[f.field]?.value, f.extractedValue);
  }
  protected changed(f: FrontPageField): boolean {
    return !!this.form.controls[f.field] && !same(this.form.controls[f.field].value, f.extractedValue);
  }
  /** Shows the "I checked this value" tick: for an unclear value kept as read, or one the server asked to confirm. */
  protected offerCheck(f: FrontPageField): boolean { return this.needsCheck(f) || this.confirmAsked().has(f.field); }
  protected setChecked(field: FrontPageFieldName, value: boolean): void { this.checks.update(c => ({ ...c, [field]: value })); }

  protected save(p: FrontPage): void {
    this.problem.set(null);
    if (this.toCheck()) { this.problem.set(`Tick ${this.toCheck() === 1 ? 'the unclear value' : `the ${this.toCheck()} unclear values`} after checking against the image, or correct them.`); return; }
    const fields = p.fields.map(f => ({ field: f.field, value: this.form.controls[f.field].value.trim() || null, checked: !!this.checks()[f.field] }));
    this.saving.set(true);
    const body = { fields, sameRollAndSubjectAccepted: this.differentExamination(), rowVersion: p.rowVersion };
    if (this.embedded()) {
      this.checking.confirmFrontPage(p.id, body).subscribe({
        next: book => { this.saving.set(false); this.notify.success(`Front page saved. Answer book ${book.number} is open for roll number ${book.rollNumber}.`); this.confirmed.emit(book); },
        error: (e: unknown) => this.saveFailed(e),
      });
      return;
    }
    this.api.save(p.id, body).subscribe({
      next: saved => { this.saving.set(false); this.notify.success(`Front page saved as ${saved.number}.`); this.page.set(saved); },
      error: (e: unknown) => this.saveFailed(e),
    });
  }

  private saveFailed(e: unknown): void {
        this.saving.set(false);
        const error = ApiError.from(e);
        if (error.status === 409 && /different examination/i.test(error.message)) { this.sameRollConflict.set(error.message); return; }
        if (error.status === 409 && /changed|someone else/i.test(error.message)) { this.notify.error(error.message); this.page.reload(); return; }
        this.confirmAsked.set(new Set(Object.entries(error.fields)
          .filter(([, messages]) => messages.some(m => m.includes('tick Checked'))).map(([field]) => field as FrontPageFieldName)));
        this.problem.set(showErrorsOn(this.form, e) ?? 'Please correct the highlighted fields.');
  }

  /** Opens the answer book of a saved front page, or the one already open for it, at the question paper step. */
  protected continueChecking(p: FrontPage): void {
    this.starting.set(true);
    this.checking.start(p.id).pipe(
      catchError((e: unknown) => ApiError.from(e).status === 409 ? this.checking.submissionOf(p.id) : throwError(() => e)),
      finalize(() => this.starting.set(false)),
    ).subscribe({
      next: book => void this.router.navigate(['/checking', book.id]),
      error: (e: unknown) => this.notify.error(ApiError.from(e).message),
    });
  }

  protected cancel(p: FrontPage, uploadAgain = false): void {
    this.forms.open<boolean>({
      title: uploadAgain ? 'Cancel this front page and upload it again?' : `Cancel ${p.number}?`,
      submit: uploadAgain ? 'Cancel and upload again' : 'Cancel front page',
      note: 'Nothing on this front page will be saved. The image and what was read stay on record as cancelled.',
      fields: [{ key: 'reason', label: 'Reason (optional)', type: 'textarea', maxLength: 500, value: uploadAgain ? 'Uploaded again with a better image.' : '' }],
      save: v => this.api.cancel(p.id, (v['reason'] as string)?.trim() || null, p.rowVersion),
    }).subscribe(() => {
      this.notify.success('Front page cancelled.');
      if (uploadAgain && this.embedded()) this.restart.emit();
      else if (uploadAgain) void this.router.navigate(['/front-pages/scan']); else this.page.reload();
    });
  }

  private fill(p: FrontPage): void {
    for (const f of p.fields) {
      const value = startValue(f);
      if (this.form.controls[f.field]) this.form.controls[f.field].setValue(value, { emitEvent: false });
      else this.form.addControl(f.field, new FormControl(value, { nonNullable: true }), { emitEvent: false });
    }
    if (p.canChange) this.form.enable({ emitEvent: false }); else this.form.disable({ emitEvent: false });
    this.checks.set(Object.fromEntries(p.fields.map(f => [f.field, f.checked])));
    this.differentExamination.set(p.sameRollAndSubjectAccepted);
    this.sameRollConflict.set(null);
    this.confirmAsked.set(new Set());
    this.edits.update(n => n + 1);
  }
}
