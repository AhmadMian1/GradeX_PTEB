import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { DocumentStatus, MarkingDocument, MarkingRow } from '../../core/api/academic.models';
import { AnswerKeyFilesApi, MarkingApi, MarkingKind } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { Field, FormDialogs } from '../../shared/form-dialog';
import { DATE, RecordStatus, statusLabel } from '../../shared/record-status';
import { StateMessage } from '../../shared/state-message';
import { ApprovalPanel } from '../approvals/approval-panel';
import { AnswerKeyFiles, keyFileProblem } from './answer-key-files';
import { switchMap } from 'rxjs';
import { ANSWER_TYPES } from './paper-structure';
import { RubricRuleDialog } from './rubric-rule-dialog';

/** Answer key or marking rubric of a paper version: both are versioned, filled in question by question, then submitted for approval. */
@Component({
  selector: 'gx-marking-tab',
  imports: [DatePipe, StateMessage, RecordStatus, ApprovalPanel, AnswerKeyFiles, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="cloud_off" [heading]="'The ' + name() + ' could not be loaded'" [message]="message" [retryable]="true" (retry)="reload()" /></div>
    } @else if (versions.value(); as list) {
      @if (!list.length) {
        <div class="gx-card"><gx-state [icon]="kind() === 'rubrics' ? 'checklist' : 'key'" [heading]="'No ' + name() + ' yet'" [message]="emptyMessage()">
          @if (writable() && can().manage) {
            @if (kind() === 'answer-keys') {
              <input #keyFile type="file" hidden accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" (change)="uploadFirst(keyFile)">
              <div class="gx-row center">
                <button mat-flat-button type="button" [disabled]="uploading()" (click)="keyFile.click()"><mat-icon>upload_file</mat-icon>{{ uploading() ? 'Uploading…' : 'Upload answer key file' }}</button>
                <button mat-stroked-button type="button" [disabled]="uploading()" (click)="create()"><mat-icon>edit</mat-icon>Type the answers in</button>
              </div>
            } @else { <button mat-flat-button type="button" (click)="create()">Start {{ name() }}</button> }
          } @else if (kind() === 'answer-keys') {
            <button mat-flat-button type="button" disabled><mat-icon>upload_file</mat-icon>Upload answer key file</button>
          }
        </gx-state></div>
      } @else {
        <div class="gx-stack">
          <section class="gx-card gx-card-pad gx-row">
            <mat-form-field subscriptSizing="dynamic"><mat-label>{{ kind() === 'rubrics' ? 'Rubric' : 'Answer key' }} version</mat-label>
              <mat-select [value]="documentId()" (valueChange)="documentId.set($event)">
                @for (v of list; track v.id) { <mat-option [value]="v.id">Version {{ v.versionNumber }}, {{ label(v.status).toLowerCase() }}</mat-option> }
              </mat-select></mat-form-field>
            @if (summary(); as v) {
              <gx-record-status [status]="v.status" />
              <span class="gx-muted gx-small grow">@if (v.approvedAt) { Approved {{ v.approvedAt | date: date }} by {{ v.approvedByName }} } @else if (document.value(); as d) { {{ done(d) }} of {{ d.rows.length }} questions complete }</span>
            }
            @if (writable() && can().manage && list[0].status !== 'draft' && list[0].status !== 'submitted') { <button mat-stroked-button type="button" (click)="create()"><mat-icon>content_copy</mat-icon>New version</button> }
          </section>
          @if (summary()?.status === 'draft' && !writable() && (paperStatus() === 'draft' || paperStatus() === 'submitted')) { <p class="gx-alert info">Copied from the previous paper version. It can be edited once this paper version is approved.</p> }
          @if (document.value(); as d) {
            <gx-approval-panel [path]="kind()" [document]="d" [name]="name()" [canManage]="can().manage" [canApprove]="can().approve" [open]="writable()" [blocked]="incomplete(d)"
              [effect]="kind() === 'rubrics' ? 'Marking and AI evaluation will use it.' : ''" (changed)="reload()" />
            @if (kind() === 'answer-keys') { <gx-answer-key-files [answerKeyId]="d.id" [editable]="editable()" (used)="reload()" /> }
            @if (kind() === 'rubrics') {
              <section class="gx-card gx-card-pad">
                <div class="gx-row"><h2 class="grow">Subject marking instructions</h2>
                  @if (editable()) { <button mat-stroked-button type="button" (click)="editInstructions(d)"><mat-icon>edit</mat-icon>{{ d.instructions ? 'Edit' : 'Add' }}</button> }</div>
                @if (d.instructions) { <p class="text">{{ d.instructions }}</p> } @else { <p class="gx-muted">None. Add guidance that applies to every question of this subject, for example how to treat units or spelling.</p> }
              </section>
            }
            <section class="gx-card">
              @for (row of d.rows; track row.question.id) {
                <article>
                  <header>
                    <div class="grow"><h3>{{ row.question.number }}. <span class="text">{{ row.question.text }}</span></h3>
                      <p class="gx-muted gx-small">{{ row.question.part }} · {{ types[row.question.answerType] }} · {{ row.question.maximumMarks }} {{ row.question.maximumMarks === 1 ? 'mark' : 'marks' }}</p></div>
                    @if (editable()) { <button mat-stroked-button type="button" [attr.aria-label]="(row.answer || row.rule ? 'Edit' : 'Add') + ' question ' + row.question.number" (click)="edit(d, row)">{{ row.answer || row.rule ? 'Edit' : 'Add' }}</button> }
                  </header>
                  @if (row.issue && d.status === 'draft') { <p class="issue gx-small"><mat-icon>error_outline</mat-icon>This question {{ row.issue }}.</p> }
                  @if (row.answer; as a) {
                    <p class="text">{{ a.modelAnswer }}</p>
                    <dl>
                      @if (a.numericalAnswer !== null) { <div><dt>Numerical answer</dt><dd>{{ a.numericalAnswer }} {{ a.unit }}</dd></div> }
                      @if (a.solution) { <div><dt>Solution</dt><dd class="text">{{ a.solution }}</dd></div> }
                      @if (a.keyPoints.length) { <div><dt>Key points</dt><dd><ul>@for (x of a.keyPoints; track $index) { <li>{{ x }}</li> }</ul></dd></div> }
                      @if (a.acceptedAlternatives.length) { <div><dt>Also accepted</dt><dd><ul>@for (x of a.acceptedAlternatives; track $index) { <li>{{ x }}</li> }</ul></dd></div> }
                      @if (a.diagramRequirements) { <div><dt>Diagram must show</dt><dd class="text">{{ a.diagramRequirements }}</dd></div> }
                      @if (a.partialMarks) { <div><dt>Partial marks</dt><dd class="text">{{ a.partialMarks }}</dd></div> }
                    </dl>
                  }
                  @if (row.rule; as r) {
                    <table class="points"><tbody>@for (p of r.points; track $index) {
                      <tr><td>{{ p.description }}@if (p.evidence) { <div class="gx-muted gx-small">Evidence: {{ p.evidence }}</div> }@if (p.allowsPartial) { <div class="gx-muted gx-small">Part marks allowed</div> }</td><td class="end">{{ p.marks }}</td></tr> }</tbody></table>
                    <dl>
                      @if (r.partialMarkingRules) { <div><dt>Partial marking</dt><dd class="text">{{ r.partialMarkingRules }}</dd></div> }
                      @if (r.zeroMarkConditions) { <div><dt>Zero marks when</dt><dd class="text">{{ r.zeroMarkConditions }}</dd></div> }
                      @if (r.numericalTolerance !== null) { <div><dt>Tolerance</dt><dd>{{ r.numericalTolerance === 0 ? 'Exact answer only' : '± ' + r.numericalTolerance + (r.toleranceType === 'percent' ? '%' : '') }}</dd></div> }
                      @if (r.alternativeMethods.length) { <div><dt>Other accepted methods</dt><dd><ul>@for (x of r.alternativeMethods; track $index) { <li>{{ x }}</li> }</ul></dd></div> }
                      @if (r.commonMistakes.length) { <div><dt>Common mistakes</dt><dd><ul>@for (x of r.commonMistakes; track $index) { <li>{{ x }}</li> }</ul></dd></div> }
                    </dl>
                  }
                </article>
              }
            </section>
          } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
        </div>
      }
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    mat-form-field { width: 220px; }
    .center { justify-content: center; }
    .grow { flex: 1 1 200px; min-width: 0; }
    article { padding: 16px 20px; border-top: 1px solid var(--gx-line); display: grid; gap: 10px; }
    article:first-child { border-top: 0; }
    header { display: flex; gap: 12px; align-items: flex-start; }
    h3 { font-size: 15px; font-weight: 600; margin: 0; }
    h2 + .text, .gx-row + .text, .gx-row + .gx-muted { margin-top: 8px; }
    .text { white-space: pre-wrap; overflow-wrap: anywhere; }
    .issue { display: flex; align-items: center; gap: 6px; color: var(--gx-amber-text); } .issue mat-icon { font-size: 18px; width: 18px; height: 18px; }
    dl { display: grid; gap: 10px; margin: 0; } dl:empty { display: none; }
    dt { color: var(--gx-muted); font-size: 13px; } dd { margin: 0; } ul { margin: 0; padding-left: 18px; }
    .points { border-collapse: collapse; max-width: 640px; width: 100%; }
    .points td { padding: 6px 0; border-bottom: 1px solid var(--gx-line); } .end { text-align: right; font-weight: 600; font-variant-numeric: tabular-nums; }
  `,
})
export class MarkingTab {
  private readonly api = inject(MarkingApi);
  private readonly keyFiles = inject(AnswerKeyFilesApi);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly forms = inject(FormDialogs);
  private readonly notify = inject(NotificationService);
  readonly kind = input.required<MarkingKind>();
  readonly paperVersionId = input.required<number>();
  readonly paperStatus = input.required<DocumentStatus>();
  readonly finished = input(false);

  protected readonly date = DATE;
  protected readonly label = statusLabel;
  protected readonly types = ANSWER_TYPES;
  protected readonly name = computed(() => this.kind() === 'rubrics' ? 'marking rubric' : 'answer key');
  protected readonly can = computed(() => this.kind() === 'rubrics'
    ? { manage: this.auth.can(Permissions.rubricsManage), approve: this.auth.can(Permissions.rubricsApprove) }
    : { manage: this.auth.can(Permissions.answerKeysManage), approve: this.auth.can(Permissions.answerKeysApprove) });
  protected readonly writable = computed(() => this.paperStatus() === 'approved' && !this.finished());
  protected readonly versions = rxResource({ params: () => ({ kind: this.kind(), id: this.paperVersionId() }), stream: ({ params }) => this.api.versions(params.kind, params.id) });
  protected readonly documentId = linkedSignal(() => this.versions.hasValue() ? this.versions.value()[0]?.id : undefined);
  protected readonly summary = computed(() => this.versions.hasValue() ? this.versions.value().find(v => v.id === this.documentId()) : undefined);
  protected readonly document = rxResource({ params: () => this.documentId(), stream: ({ params }) => this.api.get(this.kind(), params) });
  protected readonly editable = computed(() => this.writable() && this.can().manage && this.summary()?.status === 'draft');
  protected readonly errorText = computed(() => { const e = this.versions.error() ?? this.document.error(); return e ? ApiError.from(e).message : null; });

  protected readonly uploading = signal(false);
  protected readonly emptyMessage = computed(() => {
    const keys = this.kind() === 'answer-keys';
    if (this.finished()) return 'This examination is finished.';
    if (!this.writable()) return keys
      ? 'The official answer key file can be uploaded, or the answers typed in, once this question paper version is approved (Approvals).'
      : 'It can be written once this paper version is approved.';
    if (!this.can().manage) return keys ? 'Only an Exam Admin can upload or write the answer key.' : 'Only an Exam Admin can write it.';
    return keys
      ? 'Upload the official answer key file (PDF, JPG or PNG), separately from the question paper. It is read on this server and you check each answer. Or type the answers in yourself.'
      : 'Start one to fill it in question by question.';
  });

  /** Starts the draft key and uploads the official answers into it in one go. */
  protected uploadFirst(picker: HTMLInputElement): void {
    const file = picker.files?.[0];
    picker.value = '';
    if (!file) return;
    const problem = keyFileProblem(file);
    if (problem) { this.notify.error(problem); return; }
    this.uploading.set(true);
    this.api.create('answer-keys', this.paperVersionId()).pipe(switchMap(created => this.keyFiles.upload(created.id, file))).subscribe({
      next: () => { this.uploading.set(false); this.changed('Uploaded. The file is being read; check the answers when it is done.'); },
      error: e => { this.uploading.set(false); this.notify.error(ApiError.from(e).message); this.reload(); },
    });
  }

  protected done(d: MarkingDocument): number { return d.rows.filter(r => !r.issue).length; }
  protected incomplete(d: MarkingDocument): string | null {
    const left = d.rows.length - this.done(d);
    return left ? `${left} of ${d.rows.length} questions ${left === 1 ? 'is' : 'are'} incomplete. Fill in every question before submitting.` : null;
  }
  protected reload(): void { this.versions.reload(); this.document.reload(); }

  protected create(): void {
    this.api.create(this.kind(), this.paperVersionId()).subscribe({ next: () => this.changed('Draft started.'), error: () => undefined });
  }

  protected edit(d: MarkingDocument, row: MarkingRow): void {
    const save = (body: Record<string, unknown>) => this.api.saveRow(this.kind(), d.id, row.question.id, { ...body, rowVersion: (row.answer ?? row.rule)?.rowVersion });
    const saved = this.kind() === 'rubrics'
      ? this.dialog.open(RubricRuleDialog, { data: { row, save }, width: '680px', maxWidth: '95vw' }).afterClosed()
      : this.forms.open<unknown>({ title: `Answer to question ${row.question.number}`, submit: 'Save answer', note: row.question.text, width: '680px', fields: this.answerFields(row), save });
    saved.subscribe(ok => { if (ok) { this.notify.success('Saved.'); this.document.reload(); } });
  }

  private answerFields({ answer: a, question: q }: MarkingRow): Field[] {
    const numerical = q.answerType === 'numerical', diagram = q.answerType === 'diagram';
    return [
      { key: 'modelAnswer', label: 'Model answer', type: 'textarea', value: a?.modelAnswer, required: true, maxLength: 8000 },
      ...(numerical ? [
        { key: 'numericalAnswer', label: 'Numerical answer', type: 'number', value: a?.numericalAnswer, required: true },
        { key: 'unit', label: 'Unit', value: a?.unit, maxLength: 30 },
        { key: 'solution', label: 'Worked solution', type: 'textarea', value: a?.solution, maxLength: 8000 }] as Field[] : []),
      ...(diagram ? [{ key: 'diagramRequirements', label: 'What the diagram must show', type: 'textarea', value: a?.diagramRequirements, required: true, maxLength: 4000, error: 'Describe what the diagram must show.' }] as Field[] : []),
      { key: 'keyPoints', label: 'Expected key points', type: 'lines', value: a?.keyPoints, hint: 'One per line.' },
      { key: 'acceptedAlternatives', label: 'Accepted alternative answers', type: 'lines', value: a?.acceptedAlternatives, hint: 'One per line.' },
      { key: 'partialMarks', label: 'Partial marks', type: 'textarea', value: a?.partialMarks, maxLength: 4000, hint: 'For example: 1 mark for the formula, 1 for the substitution.' },
    ];
  }
  protected editInstructions(d: MarkingDocument): void {
    this.forms.open<unknown>({
      title: 'Subject marking instructions', submit: 'Save instructions', width: '640px',
      fields: [{ key: 'instructions', label: 'Instructions', type: 'textarea', value: d.instructions, maxLength: 4000 }],
      save: v => this.api.saveInstructions(d.id, v['instructions'] ?? null, d.rowVersion),
    }).subscribe(() => { this.notify.success('Instructions saved.'); this.document.reload(); });
  }
  private changed(message: string): void { this.notify.success(message); this.reload(); }
}
