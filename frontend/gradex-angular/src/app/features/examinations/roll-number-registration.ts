import { Component, OnDestroy, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { RollNumberLookup, RollNumberSubject } from '../../core/api/academic.models';
import { ExaminationsApi } from '../../core/api/academic.services';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { PageHeader } from '../../shared/page-header';
import { RecordStatus } from '../../shared/record-status';
import { StateMessage } from '../../shared/state-message';

/**
 * Screen 6: look up a roll number in the official list, check the candidate's technology, centre and
 * subjects against the examination, and register. Papers are shared: registering links the candidate
 * to each subject's paper, it never copies the paper.
 */
@Component({
  selector: 'gx-roll-number-registration',
  imports: [PageHeader, StateMessage, RecordStatus, ReactiveFormsModule, RouterLink, MatButtonModule, MatIcon, MatFormFieldModule, MatInput, MatCheckbox],
  template: `
    <gx-page-header heading="Register by roll number" [description]="exam.value() ? exam.value()!.name + ' (' + exam.value()!.code + ')' : ''">
      <a mat-button [routerLink]="['/examinations', id(), 'roll-numbers']"><mat-icon>upload_file</mat-icon>Bulk import</a>
    </gx-page-header>
    <div class="gx-stack">
      @if (exam.value(); as e) {
        @if (!e.isRegistrationOpen) { <p class="gx-alert info"><mat-icon>lock</mat-icon>Registration is closed. Roll numbers can be looked up, but registering needs registration to be open on the examination.</p> }
      }
      <section class="gx-card gx-card-pad">
        <form class="lookup" (submit)="$event.preventDefault(); lookUp()">
          <mat-form-field subscriptSizing="dynamic" class="grow"><mat-label>Roll number</mat-label>
            <input matInput [formControl]="roll" autocomplete="off" maxlength="30" autofocus>
            <mat-hint>As printed on the official list, for example 401234.</mat-hint>
            @if (roll.hasError('required')) { <mat-error>Enter a roll number.</mat-error> }
          </mat-form-field>
          <button mat-flat-button type="submit" [disabled]="searching()"><mat-icon>search</mat-icon>{{ searching() ? 'Looking up…' : 'Look up' }}</button>
        </form>
        @if (lookupError(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
      </section>

      @if (result(); as r) {
        <section class="gx-card" aria-live="polite">
          <div class="gx-card-head"><div><h2>{{ r.candidateName }}</h2><p class="gx-muted gx-small">Roll number {{ r.rollNumber }} · registration {{ r.registrationNumber }}</p></div>
            @if (r.registrationStatus) { <gx-record-status [status]="r.registrationStatus" /> }</div>
          <div class="gx-card-pad">
            <dl class="gx-facts">
              <div><dt>Father’s name</dt><dd>{{ r.fatherName ?? '–' }}</dd></div>
              <div><dt>Technology</dt><dd>{{ r.technology }}</dd></div>
              <div><dt>Centre</dt><dd>{{ r.centre ?? 'Not given' }}</dd></div>
              <div><dt>Candidate record</dt><dd>@if (r.candidateId) { <a [routerLink]="['/candidates', r.candidateId]">Open</a> } @else { Created when registered }</dd></div>
            </dl>
            @if (r.problems.length) {
              <div class="gx-alert error problems" role="alert"><mat-icon>block</mat-icon><div><strong>This candidate cannot be registered:</strong><ul>@for (p of r.problems; track p) { <li>{{ p }}</li> }</ul></div></div>
            }
          </div>
          <div class="gx-scroll"><table class="gx-table">
            <caption class="gx-small gx-muted">Subjects of {{ r.technology }} in this examination</caption>
            <thead><tr><th>@if (r.canRegister) { <span class="gx-nowrap">Register</span> }</th><th>Subject</th><th>Entered on the official list</th><th>Paper</th></tr></thead>
            <tbody>@for (s of r.subjects; track s.examinationSubjectId) {
              <tr>
                <td>@if (r.canRegister) { <mat-checkbox [checked]="chosen().has(s.examinationSubjectId)" [disabled]="!s.isEntered" (change)="toggle(s, $event.checked)" [aria-label]="'Register for ' + s.code" /> }
                  @else if (s.isRegistered) { <mat-icon class="ok" aria-label="Registered">check_circle</mat-icon> }</td>
                <td>{{ s.code }} {{ s.name }}</td>
                <td>{{ s.isEntered ? 'Yes' : 'No' }}</td>
                <td>@for (p of s.papers; track p.paperId) {
                    <div>Paper {{ p.paperType }}: @if (p.approvedVersion) { version {{ p.approvedVersion }} approved } @else { <span class="gx-muted">version {{ p.latestVersion }}, {{ p.latestStatus }}</span> }</div>
                  } @empty { <span class="gx-muted">No paper yet</span> }</td>
              </tr>
            } @empty { <tr><td colspan="4" class="gx-muted">This examination has no subjects for {{ r.technology }}.</td></tr> }</tbody>
          </table></div>
          @if (r.canRegister && canManage) {
            <div class="gx-card-pad gx-row foot">
              <span class="gx-muted gx-small grow">{{ chosen().size }} of {{ entered(r) }} entered subjects chosen. The candidate is linked to each subject’s paper; the paper is shared, never copied.</span>
              <button mat-flat-button type="button" [disabled]="saving() || !chosen().size || !exam.value()?.isRegistrationOpen" (click)="register(r)"><mat-icon>how_to_reg</mat-icon>Register candidate</button>
            </div>
          } @else if (r.registrationId) {
            <div class="gx-card-pad"><a mat-stroked-button [routerLink]="['/candidates', r.candidateId]">Open the candidate’s registration</a></div>
          }
        </section>
      } @else if (!lookupError()) {
        <div class="gx-card"><gx-state icon="badge" heading="Look up a roll number" message="Only roll numbers on the official list of this examination can be registered." /></div>
      }
    </div>
  `,
  styles: `
    .lookup { display: flex; flex-wrap: wrap; gap: 12px; align-items: flex-start; } .grow { flex: 1 1 240px; }
    .lookup button { margin-top: 6px; }
    .gx-alert { margin: 16px 0 0; } .problems ul { margin: 6px 0 0; padding-left: 18px; }
    caption { text-align: left; padding: 10px 20px 4px; }
    .ok { color: var(--gx-accent); }
    .foot { border-top: 1px solid var(--gx-line); }
  `,
})
export class RollNumberRegistration implements OnDestroy {
  private readonly api = inject(ExaminationsApi);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly canManage = inject(AuthService).can(Permissions.candidatesManage);
  protected readonly exam = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly roll = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/\S/)] });
  protected readonly result = signal<RollNumberLookup | null>(null);
  protected readonly chosen = signal(new Set<number>());
  protected readonly searching = signal(false);
  protected readonly saving = signal(false);
  protected readonly lookupError = signal<string | null>(null);
  protected readonly entered = (r: RollNumberLookup) => r.subjects.filter(s => s.isEntered).length;

  constructor() { effect(() => this.breadcrumb.current.set(this.exam.hasValue() ? this.exam.value().code : null)); }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected lookUp(): void {
    if (this.roll.invalid) return this.roll.markAsTouched();
    this.searching.set(true);
    this.lookupError.set(null);
    this.result.set(null);
    this.api.lookUpRollNumber(this.id(), this.roll.value.trim()).pipe(finalize(() => this.searching.set(false))).subscribe({
      next: r => { this.result.set(r); this.chosen.set(new Set(r.subjects.filter(s => s.isEntered && !s.isRegistered).map(s => s.examinationSubjectId))); },
      error: (e: unknown) => this.lookupError.set(ApiError.from(e).status === 404 ? `Roll number ${this.roll.value.trim()} is not on the official list of this examination.` : ApiError.from(e).message),
    });
  }

  protected toggle(s: RollNumberSubject, on: boolean): void {
    const next = new Set(this.chosen());
    if (on) next.add(s.examinationSubjectId); else next.delete(s.examinationSubjectId);
    this.chosen.set(next);
  }

  protected register(r: RollNumberLookup): void {
    this.saving.set(true);
    this.lookupError.set(null);
    this.api.registerRollNumber(this.id(), r.rollNumber, [...this.chosen()]).pipe(finalize(() => this.saving.set(false))).subscribe({
      next: () => { this.notify.success(`${r.candidateName} is registered.`); this.lookUp(); },
      error: (e: unknown) => this.lookupError.set(ApiError.from(e).message),
    });
  }
}
