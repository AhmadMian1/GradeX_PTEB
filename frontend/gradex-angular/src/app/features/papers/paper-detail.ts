import { DatePipe } from '@angular/common';
import { Component, OnDestroy, computed, effect, inject, input, linkedSignal, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatTabsModule } from '@angular/material/tabs';
import { switchMap } from 'rxjs';
import { DocumentStatus, PaperDetail, PaperVersion, VersionSummary } from '../../core/api/academic.models';
import { PapersApi } from '../../core/api/academic.services';
import { PageViewer } from '../../shared/page-viewer';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';
import { PageHeader } from '../../shared/page-header';
import { DATE, ExamTimePipe, RecordStatus, statusLabel } from '../../shared/record-status';
import { StateMessage } from '../../shared/state-message';
import { scheduleFields } from '../examinations/examination-detail';
import { ApprovalPanel } from '../approvals/approval-panel';
import { MarkingTab } from './marking-tab';
import { PaperStructure } from './paper-structure';

@Component({
  selector: 'gx-paper-detail',
  imports: [PageHeader, StateMessage, RecordStatus, ExamTimePipe, PaperStructure, MarkingTab, ApprovalPanel, PageViewer, RouterLink, DatePipe, MatButtonModule, MatIcon, MatTabsModule, MatFormFieldModule, MatSelectModule],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="description" heading="This paper could not be opened" [message]="message" [retryable]="true" (retry)="paper.reload()" /></div>
    } @else if (paper.value(); as p) {
      <gx-page-header [heading]="p.title" [description]="p.subjectCode + ' ' + p.subjectName + ', paper ' + p.paperType">
        @if (p.canPlan) {
          @if (can.schedule) { <button mat-stroked-button type="button" (click)="reschedule(p)"><mat-icon>event</mat-icon>{{ p.examDate ? 'Change date' : 'Set date' }}</button> }
          @if (can.manage) { <button mat-stroked-button type="button" (click)="edit(p)"><mat-icon>edit</mat-icon>Edit details</button> }
        }
      </gx-page-header>
      <div class="gx-stack">
        <section class="gx-card gx-card-pad">
          <dl class="gx-facts">
            <div><dt>Examination</dt><dd>{{ p.examinationName }} ({{ p.examinationCode }})</dd></div>
            <div><dt>Date</dt><dd>@if (p.examDate) { {{ p.examDate | date: 'EEE, d MMM y' }}<br>{{ p | examTime }} } @else { Not scheduled }</dd></div>
            <div><dt>Duration</dt><dd>{{ p.durationMinutes }} minutes</dd></div>
            @if (version.value(); as v) { <div><dt>Total marks</dt><dd>{{ v.totalMarks }}</dd></div> }
          </dl>
          <div class="version gx-row">
            <mat-form-field subscriptSizing="dynamic"><mat-label>Paper version</mat-label>
              <mat-select [value]="versionId()" (valueChange)="versionId.set($event)">
                @for (v of p.versions; track v.id) { <mat-option [value]="v.id">Version {{ v.versionNumber }}, {{ label(v.status).toLowerCase() }}</mat-option> }
              </mat-select></mat-form-field>
            @if (summary(); as v) {
              <gx-record-status [status]="v.status" />
              <span class="gx-muted gx-small grow">Created {{ v.createdAt | date: date }}{{ v.createdByName ? ' by ' + v.createdByName : '' }}@if (v.submittedByName) {, submitted {{ v.submittedAt | date: date }} by {{ v.submittedByName }}}@if (v.approvedAt) {, approved {{ v.approvedAt | date: date }} by {{ v.approvedByName }}}</span>
              @if (!p.isFinished) {
                @if (v.status === 'draft') {
                  @if (can.manage && version.value(); as draft) { <button mat-stroked-button type="button" (click)="editVersion(draft)">Edit marks & instructions</button> }
                } @else if (can.manage && !inProgress(p.versions[0].status)) { <button mat-stroked-button type="button" (click)="newVersion(p)"><mat-icon>content_copy</mat-icon>New version</button> }
              }
            }
          </div>
        </section>

        <mat-tab-group [selectedIndex]="startTab()" animationDuration="0" mat-stretch-tabs="false">
          <mat-tab label="Question paper"><div class="tab">
            @if (versionError(); as message) { <div class="gx-card"><gx-state icon="cloud_off" heading="The questions could not be loaded" [message]="message" [retryable]="true" (retry)="version.reload()" /></div> }
            @else if (version.value(); as v) {
              @let draft = can.manage && v.status === 'draft' && !p.isFinished;
              <div class="gx-stack">
                <gx-approval-panel path="paper-versions" [document]="v" name="paper" [canManage]="can.manage" [canApprove]="can.approve" [open]="!p.isFinished"
                  [blocked]="blocked(v)" effect="Answer keys and rubrics can then be written for it." (changed)="refresh()" />
                <section class="gx-card gx-card-pad register" aria-label="Question register">
                  <div class="gx-row">
                    <div class="grow">
                      <h2>Question register</h2>
                      @if (v.sourceUploadId) {
                        <p class="gx-muted gx-small">Original: {{ v.sourceFileName }}, {{ v.sourcePageCount }} {{ v.sourcePageCount === 1 ? 'page' : 'pages' }}.
                          @if (v.structureConfirmedAt) { Questions confirmed against it by {{ v.structureConfirmedByName }} on {{ v.structureConfirmedAt | date: date }}. }
                          @else if (v.questionsToReview) { {{ v.questionsToReview }} {{ v.questionsToReview === 1 ? 'question needs' : 'questions need' }} checking. }
                          @else { The questions have not been confirmed against it yet. }</p>
                      } @else { <p class="gx-muted gx-small">No original question paper is attached to this version.</p> }
                    </div>
                    @if (v.sourceUploadId) { <button mat-stroked-button type="button" [attr.aria-pressed]="showOriginal()" (click)="showOriginal.set(!showOriginal())"><mat-icon>{{ showOriginal() ? 'visibility_off' : 'chrome_reader_mode' }}</mat-icon>{{ showOriginal() ? 'Hide original' : 'Show original beside questions' }}</button> }
                    @if (draft) {
                      @if (!v.sourceUploadId) { <a mat-flat-button routerLink="/paper-uploads" [queryParams]="{ paperId: p.id }"><mat-icon>upload_file</mat-icon>Upload original</a> }
                      @else {
                        <button mat-stroked-button type="button" (click)="extract(v)"><mat-icon>auto_fix_high</mat-icon>{{ v.parts.length ? 'Extract again' : 'Extract questions' }}</button>
                        @if (!v.structureConfirmedAt) { <button mat-flat-button type="button" [disabled]="v.issues.length > 0 || v.questionsToReview > 0" (click)="confirmStructure(v)"><mat-icon>fact_check</mat-icon>Confirm questions</button> }
                      }
                    }
                  </div>
                </section>
                <div class="side" [class.with-original]="showOriginal() && v.sourceUploadId">
                  <gx-paper-structure [version]="v" [editable]="draft" (changed)="version.reload()" (showPage)="openPage($event)" />
                  @if (showOriginal() && v.sourceUploadId) {
                    <aside class="original" aria-label="Original question paper"><gx-page-viewer [uploadId]="v.sourceUploadId" [pageCount]="v.sourcePageCount" [(page)]="page" /></aside>
                  }
                </div>
              </div>
            }
            @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
          </div></mat-tab>
          @if (summary(); as v) {
            @if (can.keys) { <mat-tab label="Answer key"><ng-template matTabContent><div class="tab"><gx-marking-tab kind="answer-keys" [paperVersionId]="v.id" [paperStatus]="v.status" [finished]="p.isFinished" /></div></ng-template></mat-tab> }
            @if (can.rubrics) { <mat-tab label="Marking rubric"><ng-template matTabContent><div class="tab"><gx-marking-tab kind="rubrics" [paperVersionId]="v.id" [paperStatus]="v.status" [finished]="p.isFinished" /></div></ng-template></mat-tab> }
          }
        </mat-tab-group>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    .version { border-top: 1px solid var(--gx-line); margin-top: 20px; padding-top: 16px; }
    .version mat-form-field { width: 220px; }
    .grow { flex: 1 1 200px; }
    .tab { padding-top: 20px; }
    .register .grow { flex: 1 1 280px; min-width: 0; }
    .side.with-original { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 20px; align-items: start; }
    .original { position: sticky; top: 76px; display: flex; flex-direction: column; }
    @media (max-width: 1100px) { .side.with-original { grid-template-columns: 1fr; } .original { position: static; order: -1; } }
  `,
})
export class PaperDetailPage implements OnDestroy {
  private readonly api = inject(PapersApi);
  private readonly auth = inject(AuthService);
  private readonly forms = inject(FormDialogs);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });
  /** Query parameters used by links from the approvals list. */
  readonly versionParam = input(undefined, { alias: 'version', transform: numberAttribute });
  readonly tab = input<string>();

  protected readonly date = DATE;
  protected readonly label = statusLabel;
  protected readonly can = {
    manage: this.auth.can(Permissions.papersManage), approve: this.auth.can(Permissions.papersApprove), schedule: this.auth.can(Permissions.examinationsManage),
    keys: this.auth.can(Permissions.answerKeysView), rubrics: this.auth.can(Permissions.rubricsView),
  };
  protected readonly paper = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  /** Opens on the version in the link or else the newest, and moves to a new version when one is started. */
  protected readonly versionId = linkedSignal<VersionSummary[] | undefined, number | undefined>({
    source: () => this.paper.hasValue() ? this.paper.value().versions : undefined,
    computation: (versions, previous) => {
      if (!versions) return undefined;
      if (previous?.source?.[0].id === versions[0].id) return previous.value;
      return !previous?.source && versions.some(v => v.id === this.versionParam()) ? this.versionParam() : versions[0].id;
    },
  });
  protected readonly startTab = computed(() => this.tab() === 'answerKey' && this.can.keys ? 1 : this.tab() === 'rubric' && this.can.rubrics ? (this.can.keys ? 2 : 1) : 0);
  protected readonly summary = computed<VersionSummary | undefined>(() => this.paper.hasValue() ? this.paper.value().versions.find(v => v.id === this.versionId()) : undefined);
  protected readonly version = rxResource({ params: () => this.versionId(), stream: ({ params }) => this.api.version(params) });
  protected readonly errorText = computed(() => this.paper.error() ? ApiError.from(this.paper.error()).message : null);
  protected readonly versionError = computed(() => this.version.error() ? ApiError.from(this.version.error()).message : null);

  constructor() { effect(() => this.breadcrumb.current.set(this.paper.hasValue() ? this.paper.value().title : null)); }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected edit(p: PaperDetail): void {
    this.forms.open<unknown>({
      title: 'Edit paper details', submit: 'Save changes',
      fields: [
        { key: 'title', label: 'Paper title', value: p.title, required: true, maxLength: 200 },
        { key: 'paperType', label: 'Paper type', value: p.paperType, required: true, maxLength: 30, hint: 'A, B or another official type.' },
      ],
      save: v => this.api.savePaper(p.id, { ...v, rowVersion: p.rowVersion }),
    }).subscribe(() => this.changed('Changes saved.'));
  }
  protected reschedule(p: PaperDetail): void {
    this.forms.open<unknown>({
      title: 'Schedule paper', submit: 'Save schedule', width: '440px', fields: scheduleFields(p),
      save: v => this.api.schedule(p.id, { ...v, rowVersion: p.rowVersion }),
    }).subscribe(() => this.changed('Schedule saved.'));
  }
  protected editVersion(v: PaperVersion): void {
    this.forms.open<unknown>({
      title: `Version ${v.versionNumber}`, submit: 'Save changes',
      fields: [
        { key: 'totalMarks', label: 'Total marks', type: 'number', value: v.totalMarks, required: true, min: 1, max: 1000 },
        { key: 'durationMinutes', label: 'Duration in minutes', type: 'number', value: v.durationMinutes, required: true, min: 10, max: 600 },
        { key: 'instructions', label: 'Instructions', type: 'textarea', value: v.instructions, maxLength: 4000 },
      ],
      save: x => this.api.updateVersion(v.id, { ...x, rowVersion: v.rowVersion }),
    }).subscribe(() => this.changed('Changes saved.'));
  }
  protected newVersion(p: PaperDetail): void {
    this.dialogs.confirm({ title: 'Start a new version?', message: 'It starts as a copy of the latest version, with its answer key and rubric as drafts. The approved version stays in use until another person approves the new one.', confirm: 'Start new version' })
      .pipe(switchMap(() => this.api.createVersion(p.id))).subscribe({ next: () => this.changed('New version started.'), error: () => undefined });
  }
  protected readonly showOriginal = signal(true);
  protected readonly page = signal(1);
  protected openPage(page: number): void { this.showOriginal.set(true); this.page.set(page); }

  /** Why the version cannot be submitted yet, in the order the work is done. */
  protected blocked(v: PaperVersion): string | null {
    if (!v.sourceUploadId) return 'Upload the original question paper first.';
    if (v.issues.length) return 'The marks and attempt rules have to add up before this version can be submitted.';
    if (v.questionsToReview) return `Check the ${v.questionsToReview === 1 ? 'flagged question' : v.questionsToReview + ' flagged questions'} against the original.`;
    if (!v.structureConfirmedAt) return 'Confirm that the questions match the original.';
    return null;
  }
  protected extract(v: PaperVersion): void {
    this.dialogs.confirm({
      title: v.parts.length ? 'Extract the questions again?' : 'Extract the questions?',
      message: (v.parts.length ? 'The parts and questions of this draft are replaced by those read from the original. ' : '') + 'Each question must then be checked against the original before the version can be submitted.',
      confirm: 'Extract questions', destructive: v.parts.length > 0,
    }).pipe(switchMap(() => this.api.extractQuestions(v.id, v.rowVersion))).subscribe({
      next: r => { this.notify.success(r.questions === 1 ? '1 question extracted. Check it against the original.' : `${r.questions} questions extracted. Check them against the original.`); this.version.reload(); },
      error: () => this.version.reload(),
    });
  }
  protected confirmStructure(v: PaperVersion): void {
    this.dialogs.confirm({ title: 'Confirm the questions?', message: 'You confirm that the parts, questions, marks and attempt rules match the original question paper. Any later change asks for confirmation again.', confirm: 'Confirm questions' })
      .pipe(switchMap(() => this.api.confirmStructure(v.id, v.rowVersion))).subscribe({ next: () => this.changed('Questions confirmed. The paper can be submitted for approval.'), error: () => this.version.reload() });
  }
  protected inProgress(status: DocumentStatus): boolean { return status === 'draft' || status === 'submitted'; }
  protected refresh(): void { this.paper.reload(); this.version.reload(); }
  private changed(message: string): void { this.notify.success(message); this.refresh(); }
}
