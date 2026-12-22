import { DecimalPipe } from '@angular/common';
import { Component, OnDestroy, computed, effect, inject, input, numberAttribute } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { Readiness } from '../../core/api/academic.models';
import { ExaminationsApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { DialogService } from '../../shared/dialogs';
import { PageHeader } from '../../shared/page-header';
import { RecordStatus } from '../../shared/record-status';
import { StateMessage } from '../../shared/state-message';

/** Where to fix each readiness condition. */
const FIX: Record<string, { text: string; link: (id: number) => unknown[]; query?: (id: number) => Record<string, unknown> }> = {
  information: { text: 'Open the examination', link: id => ['/examinations', id] },
  upload: { text: 'Upload question papers', link: () => ['/paper-uploads'] },
  verified: { text: 'Check uploads', link: () => ['/paper-uploads'], query: () => ({ status: 'needsReview' }) },
  approved: { text: 'Open the papers', link: () => ['/papers'], query: id => ({ examinationId: id }) },
  structure: { text: 'Open the papers', link: () => ['/papers'], query: id => ({ examinationId: id }) },
  registrations: { text: 'Register candidates', link: id => ['/examinations', id, 'register'] },
  answerKeys: { text: 'Open the papers', link: () => ['/papers'], query: id => ({ examinationId: id }) },
  rubrics: { text: 'Open the papers', link: () => ['/papers'], query: id => ({ examinationId: id }) },
  examiners: { text: 'Examiner assignments', link: () => ['/assignments'], query: id => ({ examinationId: id }) },
};

/** Screen 15: the nine conditions for activating an examination, a per-paper summary, and the Activate button. */
@Component({
  selector: 'gx-activation',
  imports: [PageHeader, StateMessage, RecordStatus, DecimalPipe, RouterLink, MatButtonModule, MatIcon],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="rule" heading="The readiness check could not be loaded" [message]="message" [retryable]="true" (retry)="data.reload()" /></div>
    } @else if (data.value(); as r) {
      <gx-page-header heading="Activation" [description]="r.name + ' (' + r.code + ')'">
        <a mat-button [routerLink]="['/examinations', r.examinationId]"><mat-icon>arrow_back</mat-icon>Examination</a>
        <button mat-stroked-button type="button" (click)="data.reload()"><mat-icon>refresh</mat-icon>Check again</button>
        @if (canManage && r.status === 'scheduled') {
          <button mat-flat-button type="button" [disabled]="!r.canActivate" (click)="activate(r)"><mat-icon>play_arrow</mat-icon>Activate examination</button>
        }
      </gx-page-header>
      <div class="gx-stack">
        <section class="gx-card gx-card-pad summary">
          <dl class="gx-facts">
            <div><dt>Status</dt><dd><gx-record-status [status]="r.status" /></dd></div>
            <div><dt>Conditions met</dt><dd>{{ met(r) }} of {{ r.checks.length }}</dd></div>
            <div><dt>Papers</dt><dd>{{ r.papers.length | number }}</dd></div>
            <div><dt>Registered candidates</dt><dd>{{ r.candidates | number }}</dd></div>
          </dl>
          @if (r.status === 'inProgress') { <p class="gx-alert info"><mat-icon>check_circle</mat-icon>This examination is active. Dates, subjects and candidates can no longer change.</p> }
          @else if (r.status !== 'scheduled') { <p class="gx-alert"><mat-icon>info</mat-icon>Only a scheduled examination can be activated.</p> }
          @else if (r.canActivate) { <p class="gx-alert info"><mat-icon>task_alt</mat-icon>Every condition is met. The examination can be activated.</p> }
          @else { <p class="gx-alert"><mat-icon>pending_actions</mat-icon>The examination can be activated once every condition below is met.</p> }
        </section>

        <section class="gx-card" aria-label="Activation conditions">
          <div class="gx-card-head"><h2>Conditions</h2></div>
          <ol class="checks">
            @for (c of r.checks; track c.key; let i = $index) {
              <li [class.met]="c.isMet">
                <mat-icon [attr.aria-label]="c.isMet ? 'Met' : 'Not met'">{{ c.isMet ? 'check_circle' : 'cancel' }}</mat-icon>
                <div class="grow"><strong>{{ i + 1 }}. {{ c.label }}</strong>
                  @if (!c.isMet) { <ul class="gx-small">@for (p of c.problems.slice(0, 6); track $index) { <li>{{ p }}</li> }
                    @if (c.problems.length > 6) { <li>and {{ c.problems.length - 6 }} more</li> }</ul> }</div>
                @if (!c.isMet && fix[c.key]; as f) { <a mat-button [routerLink]="f.link(r.examinationId)" [queryParams]="f.query?.(r.examinationId)">{{ f.text }}</a> }
              </li>
            }
          </ol>
        </section>

        <section class="gx-card">
          <div class="gx-card-head"><h2>Papers</h2></div>
          <div class="gx-scroll"><table class="gx-table">
            <thead><tr><th>Subject</th><th>Original</th><th>Approved version</th><th>Questions checked</th><th>Answer key</th><th>Rubric</th>
              <th class="end">Candidates</th><th class="end">Examiners</th><th class="end">Books assigned</th></tr></thead>
            <tbody>@for (p of r.papers; track p.paperId) {
              <tr>
                <td><a [routerLink]="['/papers', p.paperId]">{{ p.subjectCode }} {{ p.subjectName }}</a>, paper {{ p.paperType }}</td>
                <td>{{ yes(p.hasUpload) }}</td><td>{{ p.approvedVersion ? 'Version ' + p.approvedVersion : 'None' }}</td><td>{{ yes(p.structureConfirmed) }}</td>
                <td>{{ p.keyApproved ? 'Approved' : 'Not approved' }}</td><td>{{ p.rubricApproved ? 'Approved' : 'Not approved' }}</td>
                <td class="end">{{ p.candidates | number }}</td><td class="end">{{ p.examiners | number }}</td>
                <td class="end" [class.short]="p.workload < p.candidates">{{ p.workload | number }}</td>
              </tr>
            } @empty { <tr><td colspan="9" class="gx-muted">No papers yet. Upload a question paper to create one.</td></tr> }</tbody>
          </table></div>
        </section>
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Checking…" /></div> }
  `,
  styles: `
    .summary .gx-alert { margin: 16px 0 0; }
    .checks { list-style: none; margin: 0; padding: 0; }
    .checks > li { display: flex; gap: 12px; align-items: flex-start; padding: 12px 20px; border-top: 1px solid var(--gx-line); }
    .checks > li > mat-icon { color: var(--gx-error-text); flex: none; } .checks > li.met > mat-icon { color: var(--gx-accent); }
    .grow { flex: 1; min-width: 0; } ul { margin: 4px 0 0; padding-left: 18px; color: var(--gx-muted); overflow-wrap: anywhere; }
    .short { color: var(--gx-warning-text); font-weight: 600; }
  `,
})
export class ActivationPage implements OnDestroy {
  private readonly api = inject(ExaminationsApi);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly fix = FIX;
  protected readonly canManage = inject(AuthService).can(Permissions.examinationsManage);
  protected readonly data = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.readiness(params) });
  protected readonly errorText = computed(() => this.data.error() ? ApiError.from(this.data.error()).message : null);
  protected readonly met = (r: Readiness) => r.checks.filter(c => c.isMet).length;
  protected readonly yes = (value: boolean) => value ? 'Yes' : 'No';

  constructor() { effect(() => this.breadcrumb.current.set(this.data.hasValue() ? this.data.value().code : null)); }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected activate(r: Readiness): void {
    this.dialogs.confirm({ title: 'Activate this examination?', message: 'Registration closes, and dates, subjects and candidates can no longer change. Examiners can then start on their assigned answer books.', confirm: 'Activate' })
      .pipe(switchMap(() => this.api.setStatus(r.examinationId, 'inProgress')))
      .subscribe({ next: () => { this.notify.success('The examination is active.'); this.data.reload(); }, error: () => this.data.reload() });
  }
}
