import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnDestroy, computed, effect, inject, input, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatStepperModule } from '@angular/material/stepper';
import { Router, RouterLink } from '@angular/router';
import { Submission } from '../../core/api/checking.models';
import { CheckingApi } from '../../core/api/checking.services';
import { FrontPage } from '../../core/api/front-page.models';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { PageHeader } from '../../shared/page-header';
import { StateMessage } from '../../shared/state-message';
import { FrontPageReview } from '../front-pages/front-page-review';
import { FrontPageScan } from '../front-pages/front-page-scan';
import { CheckingPagesStep } from './checking-pages-step';
import { CheckingPaperStep } from './checking-paper-step';
import { SubmissionStatusChip } from './checking-ui';

const optionalId = (value: unknown) => value === undefined || value === null || value === '' ? undefined : Number(value);

/**
 * The three-step checking flow (user decision, 2026-12-30): 1. scan the front page for the roll number, 2. the question paper of the
 * subject as the reference only, 3. the inside answer pages, saved and sent to AI checking. The roll number and subject stay on top.
 */
@Component({
  selector: 'gx-checking-workflow',
  imports: [PageHeader, StateMessage, SubmissionStatusChip, FrontPageScan, FrontPageReview, CheckingPaperStep, CheckingPagesStep, RouterLink, DatePipe,
    MatButtonModule, MatIcon, MatProgressBar, MatStepperModule],
  template: `
    <gx-page-header heading="Check an answer book" description="Three steps: the front page gives the roll number, the question paper is the reference, and the inside pages are checked by the AI.">
      @if (book.value(); as b) { <gx-submission-status [status]="b.status" /> }
    </gx-page-header>

    @if (book.value(); as b) {
      <div class="badge" role="status" aria-label="The answer book being checked">
        <mat-icon aria-hidden="true">badge</mat-icon>
        <span>Roll No: <strong>{{ b.rollNumber }}</strong></span><span class="sep" aria-hidden="true">|</span>
        <span>Subject: <strong>{{ b.subjectCode }}</strong>@if (b.subjectName) { <span class="gx-muted"> {{ b.subjectName }}</span> }</span>
        <span class="grow"></span><span class="gx-code gx-small">{{ b.number }}</span>
      </div>
    }

    @if (id() && book.isLoading() && !book.hasValue()) {
      <mat-progress-bar mode="indeterminate" aria-label="Loading the answer book" />
    } @else if (errorText()) {
      <gx-state icon="error_outline" heading="This answer book could not be loaded" [message]="errorText()" [retryable]="true" (retry)="book.reload()" />
    } @else {
      <mat-stepper class="gx-card stepper" [linear]="true" [selectedIndex]="selected()" (selectionChange)="selected.set($event.selectedIndex)">
        <mat-step label="Front Page (Scan Roll No.)" [completed]="!!book.value()" [editable]="!book.value()">
          @if (book.value(); as b) {
            <div class="done">
              <p><mat-icon aria-hidden="true" class="ok">check_circle</mat-icon> Front page <strong>{{ b.frontPageNumber }}</strong> was confirmed and locked
                {{ b.createdAt | date: 'd MMM y, h:mm a' }}@if (b.createdBy) { by {{ b.createdBy }}}.</p>
              <p class="gx-muted gx-small">Examination: {{ b.examinationName ?? 'not recorded' }} · Paper {{ b.paperType ?? '–' }}. The front page stays on this server and is never sent to the AI.</p>
              @if (canViewFrontPages) { <a mat-button [routerLink]="['/front-pages', b.frontPageId]"><mat-icon>contact_page</mat-icon>Open the front page</a> }
              <div class="next"><button mat-flat-button type="button" (click)="selected.set(1)">Next: Question paper<mat-icon iconPositionEnd>arrow_forward</mat-icon></button></div>
            </div>
          } @else if (frontPageId(); as fp) {
            <gx-front-page-review [id]="fp" [embedded]="true" (confirmed)="opened($event)" (restart)="frontPageId.set(null)" />
          } @else {
            <gx-front-page-scan [embedded]="true" (read)="read($event)" />
          }
        </mat-step>
        <mat-step label="Question Paper (Reference Only)" [completed]="paperReady()">
          @if (book.value(); as b) { <gx-checking-paper-step [book]="b" (changed)="book.reload()" /> }
          @if (paperReady()) {
            <div class="next">
              <span class="gx-small gx-muted">The question paper is confirmed. Next, upload the inside answer pages.</span>
              <button mat-flat-button type="button" (click)="selected.set(2)">Next: Answer pages<mat-icon iconPositionEnd>arrow_forward</mat-icon></button>
            </div>
          }
        </mat-step>
        <mat-step label="Answer Pages (Save & Check)" [completed]="sent()">
          @if (book.value(); as b) { <gx-checking-pages-step [book]="b" (changed)="book.set($event)" (reload)="book.reload()" /> }
        </mat-step>
      </mat-stepper>
    }
  `,
  styles: `
    .badge { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; margin: 0 0 14px; padding: 10px 14px; border-radius: var(--gx-radius);
      background: var(--gx-primary); color: var(--gx-white); font-size: 15px; position: sticky; top: 0; z-index: 2; }
    .badge mat-icon { color: var(--gx-white); }
    .badge .gx-muted { color: rgb(255 255 255 / 0.8); }
    .badge .gx-code { color: var(--gx-white); }
    .sep { opacity: 0.6; }
    .grow { flex: 1; }
    .stepper { padding: 4px 8px 16px; }
    .done p { margin: 6px 0; display: flex; align-items: center; gap: 6px; flex-wrap: wrap; }
    .ok { color: var(--gx-status-good-text); }
    .next { display: flex; align-items: center; justify-content: flex-end; gap: 12px; flex-wrap: wrap; margin-top: 16px; padding-top: 14px; border-top: 1px solid var(--gx-line); }
  `,
})
export class CheckingWorkflow implements OnDestroy {
  private readonly api = inject(CheckingApi);
  private readonly router = inject(Router);
  private readonly breadcrumb = inject(BreadcrumbService);
  /** Empty on /checking/new, before the front page is confirmed. */
  readonly id = input<number | undefined, unknown>(undefined, { transform: optionalId });

  protected readonly canViewFrontPages = inject(AuthService).can(Permissions.frontPagesView);
  protected readonly frontPageId = signal<number | null>(null);
  protected readonly book = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly errorText = computed(() => this.book.error() ? ApiError.from(this.book.error()).message : null);
  protected readonly paperReady = computed(() => this.book.value()?.questionPaper?.status === 'ready');
  protected readonly sent = computed(() => !['draft', 'aiFailed', 'cancelled'].includes(this.book.value()?.status ?? 'draft'));
  /** Opens on the first step that still needs work. */
  protected readonly selected = linkedSignal<number>(() => !this.book.value() ? 0 : this.paperReady() ? 2 : 1);

  constructor() {
    const destroy = inject(DestroyRef);
    let timer: ReturnType<typeof setTimeout> | undefined;
    destroy.onDestroy(() => clearTimeout(timer));
    effect(() => {
      const b = this.book.value();
      this.breadcrumb.current.set(b ? b.number : this.id() ? null : 'New');
      clearTimeout(timer);
      // While the server reads the paper or the AI checks the pages, look again every few seconds.
      if (b && ((b.status === 'queued' && b.aiConfigured) || b.status === 'evaluating' || b.questionPaper?.status === 'reading')) timer = setTimeout(() => this.book.reload(), 3000);
    });
  }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected read(page: FrontPage): void { this.frontPageId.set(page.id); }
  protected opened(book: Submission): void { void this.router.navigate(['/checking', book.id], { replaceUrl: true }); }
}
