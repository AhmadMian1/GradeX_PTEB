import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { Component, computed, effect, inject, input, linkedSignal, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { AnswerKeyFile, AnswerKeyFileStatus, AnswerKeySuggestion, UseSuggestion } from '../../core/api/academic.models';
import { AnswerKeyFilesApi } from '../../core/api/academic.services';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { DATE } from '../../shared/record-status';
import { PageViewer } from '../../shared/page-viewer';
import { StatusChip, Tone } from '../../shared/status-chip';
import { saveBlob } from '../scanning/scan-ui';

/** Same limit as the server. */
export const MAXIMUM_KEY_FILE_BYTES = 20 * 1024 * 1024;
const ACCEPTED = /\.(pdf|jpe?g|png)$/i;
/** Below this the reading must be compared with the file by a person before it is used (same as the server). */
export const REVIEW_BELOW = 0.85;

/** Why a file cannot be uploaded, or null. */
export function keyFileProblem(file: File): string | null {
  if (!ACCEPTED.test(file.name)) return 'Choose a PDF, JPG or PNG file.';
  if (file.size === 0) return 'The file is empty.';
  if (file.size > MAXIMUM_KEY_FILE_BYTES) return 'The file is larger than 20 MB.';
  return null;
}

const STATUSES: Record<AnswerKeyFileStatus, { label: string; tone: Tone }> = {
  queued: { label: 'Waiting to be read', tone: 'neutral' },
  processing: { label: 'Reading', tone: 'info' },
  needsReview: { label: 'Read: check the answers', tone: 'warn' },
  failed: { label: 'Could not be read', tone: 'bad' },
};

/** What a person has chosen for one suggestion. */
export interface SuggestionChoice { use: boolean; text: string; numericalAnswer: number | null; unit: string | null; checked: boolean; }

/** Suggestions that are confident and not yet used start selected; low-confidence ones need a tick from the person first. */
export function initialChoices(suggestions: AnswerKeySuggestion[]): Record<number, SuggestionChoice> {
  return Object.fromEntries(suggestions.map(s => [s.id, {
    use: !s.needsReview && !s.usedAt && s.current !== s.text, text: s.text, numericalAnswer: s.numericalAnswer, unit: s.unit, checked: false,
  }]));
}

/** The answers to send, or the reason they cannot be sent yet. */
export function chosenAnswers(suggestions: AnswerKeySuggestion[], choices: Record<number, SuggestionChoice>): { answers: UseSuggestion[]; problem: string | null } {
  const picked = suggestions.filter(s => choices[s.id]?.use);
  const problems: string[] = [];
  for (const s of picked) {
    const c = choices[s.id];
    if (!c.text.trim()) problems.push(`question ${s.number} has no answer text`);
    else if (s.needsReview && !c.checked) problems.push(`question ${s.number} was read with low confidence: compare it with the file and tick "I checked it"`);
    else if (s.answerType === 'numerical' && c.numericalAnswer === null) problems.push(`question ${s.number} needs its numerical answer`);
  }
  return {
    answers: picked.map(s => ({ suggestionId: s.id, text: choices[s.id].text.trim(), numericalAnswer: choices[s.id].numericalAnswer, unit: choices[s.id].unit?.trim() || null, checked: choices[s.id].checked })),
    problem: problems.length ? `Not yet: ${problems.join('; ')}.` : null,
  };
}

/**
 * The official answers, uploaded as a file on their own, separate from the question paper. The file is read on this server only;
 * each answer it finds is a suggestion that a person compares with the file and chooses to put into the draft key.
 */
@Component({
  selector: 'gx-answer-key-files',
  imports: [DatePipe, DecimalPipe, PercentPipe, PageViewer, StatusChip, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIcon, MatInputModule],
  template: `
    <section class="gx-card">
      <div class="gx-card-head">
        <div><h2>Official answer key file</h2>
          <p class="gx-muted gx-small">Upload the official answers here, separately from the question paper. The file is read on this server; nothing goes into the key until you choose it below.</p>
          @if (!editable()) { <p class="gx-muted gx-small">Files can only be uploaded to a draft version of the answer key, by an Exam Admin. For an approved key, start a <b>New version</b> above.</p> }</div>
        @if (editable()) {
          <input #picker type="file" hidden accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" (change)="pick(picker)">
          <button mat-flat-button type="button" [disabled]="uploading()" (click)="picker.click()"><mat-icon>upload_file</mat-icon>{{ uploading() ? 'Uploading…' : 'Upload answer key file' }}</button>
        }
      </div>
      @if (files.error()) {
        <p class="gx-alert pad" role="alert">The files could not be loaded. <button class="gx-link" type="button" (click)="files.reload()">Try again</button></p>
      } @else if (files.value(); as list) {
        @if (!list.length) {
          <p class="gx-muted pad">No file uploaded. @if (editable()) { Upload a PDF, JPG or PNG of the official answers (up to 20 MB), or type each answer in below. }</p>
        } @else {
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>File</th><th>Status</th><th>Answers found</th><th>Put in the key</th><th>Uploaded</th><th><span class="cdk-visually-hidden">Actions</span></th></tr></thead>
            <tbody>@for (f of list; track f.id) {
              <tr [class.chosen]="f.id === selectedId()">
                <td>{{ f.fileName }}<div class="gx-muted gx-small">{{ f.pageCount }} {{ f.pageCount === 1 ? 'page' : 'pages' }} · {{ f.sizeBytes / 1048576 | number: '1.1-1' }} MB</div></td>
                <td><gx-status [tone]="status(f).tone">{{ status(f).label }}</gx-status>@if (f.error) { <div class="gx-small error">{{ f.error }}</div> }</td>
                <td>{{ f.status === 'needsReview' ? f.found : '' }}@if (f.meanConfidence !== null) { <div class="gx-muted gx-small">{{ f.meanConfidence | percent }} confidence</div> }</td>
                <td>{{ f.used }}</td>
                <td class="gx-nowrap">{{ f.uploadedAt | date: date }}<div class="gx-muted gx-small">{{ f.uploadedBy }}</div></td>
                <td class="gx-nowrap end">
                  @if (f.status === 'needsReview') { <button mat-button type="button" (click)="selectedId.set(f.id)">{{ editable() ? 'Check answers' : 'View' }}</button> }
                  @if (editable() && (f.status === 'failed' || f.status === 'needsReview')) { <button mat-button type="button" (click)="readAgain(f)">Read again</button> }
                  <button mat-icon-button type="button" [attr.aria-label]="'Download ' + f.fileName" (click)="download(f)"><mat-icon>download</mat-icon></button>
                </td>
              </tr> }</tbody>
          </table></div>
        }
      }
    </section>

    @if (selectedId() !== null) {
      <section class="gx-card review">
        @if (detail.error(); as e) {
          <p class="gx-alert pad" role="alert">{{ message(e) }} <button class="gx-link" type="button" (click)="detail.reload()">Try again</button></p>
        } @else if (detail.value(); as d) {
          <div class="gx-card-head">
            <div><h2>Answers read from {{ d.file.fileName }}</h2>
              <p class="gx-muted gx-small">Compare each answer with the file. Answers read with less than {{ reviewBelow | percent }} confidence can only be used after you tick "I checked it".</p></div>
            <button mat-icon-button type="button" aria-label="Close" (click)="selectedId.set(null)"><mat-icon>close</mat-icon></button>
          </div>
          @if (d.missing.length) { <p class="gx-alert info pad-x">No answer found for {{ d.missing.length === 1 ? 'question' : 'questions' }} {{ d.missing.join(', ') }}. Type {{ d.missing.length === 1 ? 'it' : 'them' }} in below.</p> }
          @if (d.keyStatus !== 'draft') { <p class="gx-alert info pad-x">This answer key version is no longer a draft, so these answers can only be viewed.</p> }
          <div class="split">
            <div class="list">
              @if (canUse()) {
                <div class="gx-row tools"><button mat-stroked-button type="button" (click)="selectConfident()">Select all at {{ reviewBelow | percent }} or above</button>
                  <button mat-button type="button" (click)="selectNone()">Clear selection</button></div>
              }
              @for (s of d.suggestions; track s.id) {
                @let c = choices()[s.id];
                <article [class.low]="s.needsReview">
                  <header class="gx-row">
                    @if (canUse()) { <mat-checkbox [checked]="c.use" (change)="set(s.id, { use: $event.checked })" [aria-label]="'Use the answer to question ' + s.number" /> }
                    <h3 class="grow">Question {{ s.number }}</h3>
                    <gx-status [tone]="s.needsReview ? 'warn' : 'good'">{{ s.confidence | percent }}{{ s.needsReview ? ', check it' : '' }}</gx-status>
                    @if (s.page) { <button class="gx-link gx-small" type="button" (click)="page.set(s.page)">Page {{ s.page }}</button> }
                  </header>
                  <p class="gx-muted gx-small question">{{ s.questionText }}</p>
                  @if (canUse()) {
                    <mat-form-field subscriptSizing="dynamic"><mat-label>Answer</mat-label>
                      <textarea matInput rows="3" maxlength="8000" [value]="c.text" (input)="set(s.id, { text: text($event) })"></textarea></mat-form-field>
                    @if (s.answerType === 'numerical') {
                      <div class="gx-row">
                        <mat-form-field subscriptSizing="dynamic"><mat-label>Numerical answer</mat-label>
                          <input matInput type="number" [value]="c.numericalAnswer ?? ''" (input)="set(s.id, { numericalAnswer: number($event) })"></mat-form-field>
                        <mat-form-field subscriptSizing="dynamic"><mat-label>Unit</mat-label>
                          <input matInput maxlength="30" [value]="c.unit ?? ''" (input)="set(s.id, { unit: text($event) })"></mat-form-field>
                      </div>
                    }
                    @if (s.needsReview) { <mat-checkbox [checked]="c.checked" (change)="set(s.id, { checked: $event.checked })">I checked it against the file</mat-checkbox> }
                  } @else {
                    <p class="text">{{ s.text }}@if (s.numericalAnswer !== null) { <br>= {{ s.numericalAnswer }} {{ s.unit }} }</p>
                  }
                  @if (s.note) { <p class="gx-small note"><mat-icon aria-hidden="true">info</mat-icon>{{ s.note }}</p> }
                  <p class="gx-muted gx-small">@if (s.current) { The key now says: <span class="text">{{ s.current }}</span> } @else { The key has no answer for this question yet. }
                    @if (s.usedAt) { <br>Used {{ s.usedAt | date: date }} by {{ s.usedBy }}. }</p>
                </article>
              } @empty { <p class="gx-muted pad">No answers could be matched to the questions of this paper. Type them in below, or upload a clearer file.</p> }
            </div>
            <gx-page-viewer class="viewer" [source]="source()" [pageCount]="d.file.pageCount" [(page)]="page" [label]="'answer key file ' + d.file.fileName" />
          </div>
          @if (canUse() && d.suggestions.length) {
            <div class="foot gx-row">
              @if (problem(); as p) { <p class="gx-small error grow" role="alert">{{ p }}</p> } @else { <span class="gx-muted gx-small grow">{{ picked() }} {{ picked() === 1 ? 'answer' : 'answers' }} selected. They replace what the key says now for those questions.</span> }
              <button mat-flat-button type="button" [disabled]="!picked() || !!problem() || saving()" (click)="use()">{{ saving() ? 'Saving…' : 'Use selected answers' }}</button>
            </div>
          }
        } @else { <p class="gx-muted pad">Loading…</p> }
      </section>
    }
  `,
  styles: `
    :host { display: grid; gap: 20px; }
    h2 { margin: 0 0 4px; font-size: 16px; } h3 { margin: 0; font-size: 15px; font-weight: 600; }
    .pad { padding: 0 20px 20px; margin: 0; } .pad-x { margin: 0 20px 12px; }
    .grow { flex: 1 1 160px; min-width: 0; }
    .end { text-align: right; } tr.chosen td { background: var(--gx-bg); }
    .error { color: var(--gx-status-bad-text); }
    .split { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 16px; padding: 0 20px 16px; align-items: start; }
    @media (max-width: 1000px) { .split { grid-template-columns: minmax(0, 1fr); } }
    .viewer { position: sticky; top: 12px; }
    .list { display: grid; gap: 12px; } .tools { margin-bottom: 4px; }
    article { border: 1px solid var(--gx-line); border-radius: var(--gx-radius); padding: 12px 14px; display: grid; gap: 8px; }
    article.low { border-color: var(--gx-warning-border); }
    article p { margin: 0; } .question { white-space: pre-wrap; }
    .text { white-space: pre-wrap; overflow-wrap: anywhere; }
    .note { display: flex; gap: 6px; align-items: flex-start; color: var(--gx-amber-text); } .note mat-icon { font-size: 18px; width: 18px; height: 18px; }
    mat-form-field { width: 100%; } .gx-row mat-form-field { width: auto; flex: 1 1 140px; }
    .foot { padding: 14px 20px; border-top: 1px solid var(--gx-line); position: sticky; bottom: 0; background: var(--gx-white); }
  `,
})
export class AnswerKeyFiles {
  private readonly api = inject(AnswerKeyFilesApi);
  private readonly notify = inject(NotificationService);
  readonly answerKeyId = input.required<number>();
  /** The key is a draft and the person may change it. */
  readonly editable = input(false);
  /** Answers were written into the key. */
  readonly used = output<void>();

  protected readonly date = DATE;
  protected readonly reviewBelow = REVIEW_BELOW;
  protected readonly uploading = signal(false);
  protected readonly saving = signal(false);
  protected readonly page = signal(1);
  protected readonly files = rxResource({ params: () => this.answerKeyId(), stream: ({ params }) => this.api.list(params) });
  /** The file being checked: the newest read one until the person picks another. */
  protected readonly selectedId = linkedSignal<AnswerKeyFile[] | undefined, number | null>({
    source: () => this.files.value(),
    computation: (list, previous) => {
      if (previous?.value != null && list?.some(f => f.id === previous.value && f.status === 'needsReview')) return previous.value;
      // Once the list was shown, a closed review stays closed when the list refreshes.
      if (previous?.source !== undefined) return null;
      return list?.find(f => f.status === 'needsReview')?.id ?? null;
    },
  });
  protected readonly detail = rxResource({ params: () => this.selectedId() ?? undefined, stream: ({ params }) => this.api.get(params) });
  protected readonly choices = linkedSignal(() => initialChoices(this.detail.value()?.suggestions ?? []));
  protected readonly canUse = computed(() => this.editable() && this.detail.value()?.keyStatus === 'draft');
  protected readonly source = computed(() => { const id = this.selectedId(); return (page: number) => this.api.page(id!, page); });
  private readonly chosen = computed(() => chosenAnswers(this.detail.value()?.suggestions ?? [], this.choices()));
  protected readonly picked = computed(() => this.chosen().answers.length);
  protected readonly problem = computed(() => this.chosen().problem);

  constructor() {
    // Reading takes a while: look again every few seconds while a file waits or is being read.
    effect(onCleanup => {
      const busy = this.files.value()?.some(f => f.status === 'queued' || f.status === 'processing');
      if (!busy) return;
      const timer = setTimeout(() => this.files.reload(), 4000);
      onCleanup(() => clearTimeout(timer));
    });
    effect(() => { this.selectedId(); this.page.set(1); });
  }

  protected status(f: AnswerKeyFile) { return STATUSES[f.status]; }
  protected message(e: unknown): string { return ApiError.from(e).message; }
  protected text(e: Event): string { return (e.target as HTMLInputElement | HTMLTextAreaElement).value; }
  protected number(e: Event): number | null { const v = (e.target as HTMLInputElement).value; return v === '' || isNaN(+v) ? null : +v; }

  protected set(id: number, change: Partial<SuggestionChoice>): void {
    this.choices.update(all => ({ ...all, [id]: { ...all[id], ...change } }));
  }
  protected selectConfident(): void {
    const list = this.detail.value()?.suggestions ?? [];
    this.choices.update(all => ({ ...all, ...Object.fromEntries(list.filter(s => !s.needsReview).map(s => [s.id, { ...all[s.id], use: true }])) }));
  }
  protected selectNone(): void { this.choices.update(all => Object.fromEntries(Object.entries(all).map(([k, c]) => [k, { ...c, use: false }]))); }

  protected pick(picker: HTMLInputElement): void {
    const file = picker.files?.[0];
    picker.value = '';
    if (!file) return;
    const problem = keyFileProblem(file);
    if (problem) { this.notify.error(problem); return; }
    this.uploading.set(true);
    this.api.upload(this.answerKeyId(), file).subscribe({
      next: () => { this.uploading.set(false); this.notify.success('Uploaded. The file is being read; this page updates when it is done.'); this.files.reload(); },
      error: e => { this.uploading.set(false); this.notify.error(ApiError.from(e).message); },
    });
  }

  protected readAgain(f: AnswerKeyFile): void {
    this.api.readAgain(f.id).subscribe({ next: () => { this.notify.success('The file will be read again.'); this.files.reload(); }, error: () => undefined });
  }

  protected download(f: AnswerKeyFile): void {
    this.api.original(f.id).subscribe({ next: blob => saveBlob(blob, f.fileName), error: () => undefined });
  }

  protected use(): void {
    const id = this.selectedId();
    const { answers, problem } = this.chosen();
    if (id === null || problem || !answers.length) return;
    this.saving.set(true);
    this.api.use(id, answers).subscribe({
      next: r => {
        this.saving.set(false);
        this.notify.success(`${r.used} ${r.used === 1 ? 'answer' : 'answers'} put into the key. Check the key below, then submit it for approval.`);
        this.files.reload(); this.detail.reload(); this.used.emit();
      },
      error: e => { this.saving.set(false); this.notify.error(ApiError.from(e).message); },
    });
  }
}
