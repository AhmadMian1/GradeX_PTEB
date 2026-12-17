import { Component, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { finalize, switchMap } from 'rxjs';
import { OfficialRollNumber } from '../../core/api/academic.models';
import { ExaminationsApi } from '../../core/api/academic.services';
import { Permissions } from '../../core/auth/permissions';
import { NotificationService } from '../../core/ui/notification.service';
import { Can } from '../../shared/can.directive';
import { Cell, Column, DataTable } from '../../shared/data-table';
import { DialogService } from '../../shared/dialogs';
import { PageHeader } from '../../shared/page-header';
import { PagedList } from '../../shared/paged-list';
import { RecordStatus } from '../../shared/record-status';
import { SearchField } from '../../shared/search-field';

@Component({
  selector: 'gx-official-roll-numbers',
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, MatButtonModule, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Official roll numbers" [description]="(exam.value()?.name ?? '') + '. Candidates can be registered only with a roll number on this list.'">
      <ng-container *gxCan="P.candidatesManage">
        <a mat-button href="/official-roll-numbers.csv" download><mat-icon>download</mat-icon>Template</a>
        @if (exam.value()?.canPlan) {
          <input #file type="file" accept=".csv,text/csv" hidden (change)="upload(file)">
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="file.click()"><mat-icon>upload_file</mat-icon>Import CSV</button>
        }
        @if (exam.value()?.isRegistrationOpen) { <button mat-flat-button type="button" [disabled]="busy()" (click)="registerAll()"><mat-icon>how_to_reg</mat-icon>Register everyone</button> }
      </ng-container>
    </gx-page-header>
    @if (problems(); as p) {
      <div class="gx-alert error problems" role="alert"><div><strong>{{ p.heading }}</strong><ul>@for (line of p.lines; track $index) { <li>{{ line }}</li> }</ul></div>
        <button mat-icon-button type="button" aria-label="Dismiss" (click)="problems.set(null)"><mat-icon>close</mat-icon></button></div>
    }
    @if (exam.value()?.status === 'scheduled' && !exam.value()?.isRegistrationOpen) { <p class="gx-alert info note">Registration is closed. Open it on the examination page to register candidates.</p> }
    <section class="gx-card">
      <div class="gx-filters">
        <gx-search class="grow" label="Search roll number, registration number or name" [value]="list.query()['search']" (search)="list.update({ search: $event })" />
        <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
          <mat-select [value]="list.query()['isRegistered'] ?? ''" (valueChange)="list.update({ isRegistered: $event })">
            <mat-option value="">Any status</mat-option><mat-option value="true">Registered</mat-option><mat-option value="false">Not registered</mat-option>
          </mat-select></mat-form-field>
        @if (list.filtered()) { <button mat-button type="button" (click)="list.clear()">Clear filters</button> }
      </div>
      <gx-data-table label="Official roll numbers" [list]="list" [columns]="columns" emptyText="No roll numbers yet. Import the official list as a CSV file.">
        <ng-template gxCell="status" let-r><gx-record-status [status]="r.isRegistered ? 'registered' : 'notRegistered'" /></ng-template>
        <ng-template gxCell="actions" let-r>
          @if (!r.isRegistered && exam.value()?.canPlan) { <button *gxCan="P.candidatesManage" mat-icon-button type="button" [attr.aria-label]="'Remove ' + r.rollNumber" (click)="remove(r)"><mat-icon>delete</mat-icon></button> }
        </ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `.problems, .note { margin-bottom: 20px; } .problems { justify-content: space-between; } ul { margin: 6px 0 0; padding-left: 18px; max-height: 240px; overflow: auto; }`,
})
export class OfficialRollNumbers {
  private readonly api = inject(ExaminationsApi);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly P = Permissions;
  protected readonly busy = signal(false);
  protected readonly problems = signal<{ heading: string; lines: string[] } | null>(null);
  private readonly examination = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly exam = { value: computed(() => this.examination.hasValue() ? this.examination.value() : undefined) };
  protected readonly list = new PagedList<OfficialRollNumber>(q => this.api.officialList(this.id(), q));
  protected readonly columns: Column[] = [
    { key: 'rollNumber', label: 'Roll number' }, { key: 'registrationNumber', label: 'Registration number' }, { key: 'candidateName', label: 'Candidate' },
    { key: 'fatherName', label: 'Father’s name' }, { key: 'technology', label: 'Technology' }, { key: 'status', label: 'Status' }, { key: 'actions', label: '', align: 'end' },
  ];

  protected upload(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = ''; // so the same file can be chosen again after a correction
    if (!file) return;
    this.start();
    this.api.importOfficialList(this.id(), file).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: r => {
        if (r.errors.length) return this.problems.set({ heading: 'Nothing was imported. Correct these lines and import the file again.', lines: r.errors });
        this.notify.success(`Imported: ${r.added} added, ${r.updated} updated, ${r.unchanged} unchanged.`);
        this.list.reload();
      },
      error: () => undefined, // already shown by the interceptor
    });
  }

  protected registerAll(): void {
    this.dialogs.confirm({ title: 'Register everyone on the list?', message: 'Everyone not registered yet is registered for all subjects of their technology. Missing candidate records are created from the official list.', confirm: 'Register everyone' })
      .pipe(switchMap(() => { this.start(); return this.api.registerOfficial(this.id()).pipe(finalize(() => this.busy.set(false))); })).subscribe({
        next: r => {
          this.notify.success(r.registered === 1 ? '1 candidate registered.' : `${r.registered} candidates registered.`);
          if (r.skipped.length) this.problems.set({ heading: 'These candidates were not registered:', lines: r.skipped });
          this.list.reload();
        },
        error: () => undefined,
      });
  }

  protected remove(r: OfficialRollNumber): void {
    this.dialogs.confirm({ title: 'Remove this roll number?', message: `${r.rollNumber} (${r.candidateName}) will be taken off the official list.`, confirm: 'Remove', destructive: true })
      .pipe(switchMap(() => this.api.removeOfficial(r.id))).subscribe({ next: () => { this.notify.success('Roll number removed.'); this.list.reload(); }, error: () => undefined });
  }

  private start(): void { this.busy.set(true); this.problems.set(null); }
}
