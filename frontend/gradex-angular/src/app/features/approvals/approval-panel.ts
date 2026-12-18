import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { Observable, switchMap } from 'rxjs';
import { DocumentEventType, DocumentHistory, DocumentStatus } from '../../core/api/academic.models';
import { ApprovalsApi, DocumentPath } from '../../core/api/academic.services';
import { NotificationService } from '../../core/ui/notification.service';
import { DATE_TIME } from '../../shared/audit-activity';
import { DialogService } from '../../shared/dialogs';
import { FormDialogs } from '../../shared/form-dialog';

export interface ReviewedDocument { id: number; versionNumber: number; status: DocumentStatus; rowVersion: string; }

const SHORT_HISTORY = 4;
const DECISIONS: DocumentEventType[] = ['submitted', 'withdrawn', 'rejected', 'approved'];

/** Submit, withdraw, approve and reject for one version, with its full history. The same rules apply to papers, answer keys and rubrics. */
@Component({
  selector: 'gx-approval-panel',
  imports: [DatePipe, MatButtonModule, MatIcon],
  template: `
    <section class="gx-card" [attr.aria-label]="'Approval of this ' + name()">
      <div class="gx-card-head">
        <div class="grow"><h2>Approval</h2><p class="gx-muted gx-small">{{ guidance() }}</p></div>
        @if (open()) {
          <div class="gx-row">
            @if (document().status === 'draft' && canManage()) {
              <button mat-flat-button type="button" [disabled]="!!blocked()" (click)="submit()"><mat-icon>send</mat-icon>Submit for approval</button>
            } @else if (document().status === 'submitted') {
              @if (canManage()) { <button mat-stroked-button type="button" (click)="withdraw()"><mat-icon>undo</mat-icon>Withdraw</button> }
              @if (canReview()) {
                <button mat-stroked-button type="button" (click)="reject()"><mat-icon>block</mat-icon>Reject</button>
                <button mat-flat-button type="button" (click)="approve()"><mat-icon>verified</mat-icon>Approve {{ name() }}</button>
              }
            }
          </div>
        }
      </div>
      @if (rejection(); as r) {
        <div class="gx-alert returned"><mat-icon>feedback</mat-icon><div><strong>Rejected by {{ r.userName }}</strong><p class="comment">{{ r.comment }}</p></div></div>
      }
      @if (history.error()) {
        <p class="note">The history could not be loaded. <button mat-button type="button" (click)="history.reload()">Try again</button></p>
      } @else if (loaded(); as h) {
        <ol>
          @for (e of showAll() ? h.events : h.events.slice(0, shortHistory); track e.id) {
            <li>
              <div class="what">{{ e.description }}</div>
              @if (e.comment) { <p class="comment">{{ e.comment }}</p> }
              <div class="gx-muted gx-small">{{ e.userName }} · <time [attr.datetime]="e.occurredAt">{{ e.occurredAt | date: dateTime }}</time></div>
            </li>
          }
        </ol>
        @if (h.events.length > shortHistory) {
          <p class="more"><button mat-button type="button" (click)="showAll.set(!showAll())">{{ showAll() ? 'Show less' : 'Show all ' + h.events.length + ' entries' }}</button></p>
        }
      } @else { <p class="note gx-muted">Loading…</p> }
    </section>
  `,
  styles: `
    .grow { flex: 1 1 240px; min-width: 0; }
    .returned { margin: 0 20px 16px; } .returned div { min-width: 0; }
    .comment { white-space: pre-wrap; overflow-wrap: anywhere; margin: 4px 0; }
    ol { list-style: none; margin: 0; padding: 0; } li { padding: 11px 20px; border-top: 1px solid var(--gx-line); }
    .what { overflow-wrap: anywhere; }
    .more { margin: 0; padding: 4px 8px; border-top: 1px solid var(--gx-line); } .note { padding: 4px 20px 16px; margin: 0; }
  `,
})
export class ApprovalPanel {
  private readonly api = inject(ApprovalsApi);
  private readonly dialogs = inject(DialogService);
  private readonly forms = inject(FormDialogs);
  private readonly notify = inject(NotificationService);

  readonly path = input.required<DocumentPath>();
  /** Pass the freshly loaded object, so that the history follows every change. */
  readonly document = input.required<ReviewedDocument>();
  readonly name = input.required<string>();
  readonly canManage = input(false);
  readonly canApprove = input(false);
  /** False when the document can no longer move, for example because its examination is closed. */
  readonly open = input(true);
  /** Why the version cannot be submitted yet. */
  readonly blocked = input<string | null>(null);
  /** What approving leads to. */
  readonly effect = input('');
  readonly changed = output<void>();

  protected readonly dateTime = DATE_TIME;
  protected readonly shortHistory = SHORT_HISTORY;
  protected readonly showAll = signal(false);
  protected readonly history = rxResource({
    params: () => ({ path: this.path(), document: this.document() }),
    stream: ({ params }) => this.api.history(params.path, params.document.id),
  });
  /** Keeps the previous history on screen while it is read again. */
  protected readonly loaded = linkedSignal<DocumentHistory | undefined, DocumentHistory | undefined>({
    source: () => this.history.hasValue() ? this.history.value() : undefined,
    computation: (value, previous) => value ?? previous?.value,
  });
  protected readonly canReview = computed(() => this.canApprove() && this.history.hasValue() && !this.history.value().isOwnWork);
  protected readonly rejection = computed(() => {
    const latest = this.document().status === 'draft' ? this.loaded()?.events.find(e => DECISIONS.includes(e.type)) : undefined;
    return latest?.type === 'rejected' ? latest : undefined;
  });
  protected readonly guidance = computed(() => {
    const status = this.document().status;
    if (status === 'approved') return 'Approved and locked.';
    if (status === 'superseded') return 'Replaced by a newer version.';
    if (!this.open()) return 'This version cannot be submitted or approved at the moment.';
    if (status === 'draft') return this.blocked() ?? 'Ready to submit. Someone who has not worked on this version must then approve it.';
    return this.canApprove() && this.loaded()?.isOwnWork
      ? 'Waiting for approval. You worked on this version, so another person must review it.'
      : 'Waiting for approval. The version is locked until it is approved, rejected or withdrawn.';
  });

  protected submit(): void {
    this.confirm('Submit for approval?', `Version ${this.document().versionNumber} will be locked while another person reviews it.`, 'Submit', 'submit', 'Submitted for approval.');
  }
  protected withdraw(): void {
    this.confirm('Withdraw from approval?', 'The version becomes a draft again, so it can be changed and submitted later.', 'Withdraw', 'withdraw', 'Withdrawn. The version is a draft again.');
  }
  protected approve(): void {
    const { id, rowVersion, versionNumber } = this.document();
    this.finish(this.forms.open<unknown>({
      title: `Approve this ${this.name()}?`, submit: `Approve ${this.name()}`,
      note: `Version ${versionNumber} will be locked and replaces any version approved earlier. ${this.effect()}`.trim(),
      fields: [{ key: 'comment', label: 'Comment', type: 'textarea', maxLength: 1000 }],
      save: v => this.api.approve(this.path(), id, rowVersion, v['comment'] ?? null),
    }), 'Approved.');
  }
  protected reject(): void {
    const { id, rowVersion } = this.document();
    this.finish(this.forms.open<unknown>({
      title: `Reject this ${this.name()}?`, submit: 'Reject', note: 'The version goes back to its authors as a draft, together with your reason.',
      fields: [{ key: 'reason', label: 'What has to change', type: 'textarea', required: true, maxLength: 1000, error: 'Say what has to change.' }],
      save: v => this.api.reject(this.path(), id, rowVersion, v['reason']),
    }), 'Rejected and returned to its authors.');
  }

  private confirm(title: string, message: string, confirm: string, step: 'submit' | 'withdraw', done: string): void {
    const { id, rowVersion } = this.document();
    this.finish(this.dialogs.confirm({ title, message, confirm }).pipe(switchMap(() => this.api.move(this.path(), id, step, rowVersion))), done);
  }
  private finish(action: Observable<unknown>, message: string): void {
    // The interceptor reports errors; reading again shows what someone else may have changed.
    action.subscribe({ next: () => { this.notify.success(message); this.changed.emit(); }, error: () => this.changed.emit() });
  }
}
