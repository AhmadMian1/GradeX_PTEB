import { Component, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { RouterLink } from '@angular/router';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { finalize, switchMap } from 'rxjs';
import { ImportResult, ImportRow, OfficialRollNumber } from '../../core/api/academic.models';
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
  imports: [PageHeader, DataTable, Cell, SearchField, RecordStatus, Can, RouterLink, MatButtonModule, MatCheckbox, MatIcon, MatFormFieldModule, MatSelectModule],
  template: `
    <gx-page-header heading="Official roll numbers" [description]="(exam.value()?.name ?? '') + '. Candidates can be registered only with a roll number on this list.'">
      <a *gxCan="P.candidatesView" mat-button [routerLink]="['/examinations', id(), 'register']"><mat-icon>person_add</mat-icon>Register one candidate</a>
      <ng-container *gxCan="P.candidatesManage">
        <a mat-button href="/official-roll-numbers.csv" download><mat-icon>download</mat-icon>Template</a>
        @if (exam.value()?.canPlan) {
          <input #file type="file" accept=".csv,.xlsx,.xls,text/csv,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet,application/vnd.ms-excel" hidden (change)="upload(file)">
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="file.click()"><mat-icon>upload_file</mat-icon>Import Excel or CSV</button>
        }
        @if (exam.value()?.isRegistrationOpen) { <button mat-flat-button type="button" [disabled]="busy()" (click)="registerAll()"><mat-icon>how_to_reg</mat-icon>Register everyone</button> }
      </ng-container>
    </gx-page-header>
    @if (exam.value()?.canPlan) {
      <p *gxCan="P.candidatesManage" class="options gx-small"><mat-checkbox [checked]="validOnly()" (change)="validOnly.set($event.checked)">Import the correct rows even if some rows are wrong</mat-checkbox>
        <span class="gx-muted">Columns: RollNumber, RegistrationNumber, CandidateName, TechnologyCode, and optionally FatherName, Centre, SubjectCodes (separated by semicolons).</span></p>
    }
    @if (imported(); as r) {
      <section class="gx-card report" aria-label="Import results">
        <div class="gx-card-head">
          <div><h2>Import results</h2>
            <p class="gx-small" [class.bad]="!r.saved">@if (r.saved) { Saved: {{ r.added }} added, {{ r.updated }} updated, {{ r.unchanged }} unchanged@if (r.failed) {, {{ r.failed }} rows skipped} } @else { Nothing was saved because {{ r.failed }} {{ r.failed === 1 ? 'row is' : 'rows are' }} wrong. Correct the file and import it again, or tick the option above to import only the correct rows. }</p></div>
          <div class="gx-row">
            @if (r.failed) { <button mat-stroked-button type="button" (click)="downloadFailed(r)"><mat-icon>download</mat-icon>Download rows to correct</button> }
            <button mat-icon-button type="button" aria-label="Close the import results" (click)="imported.set(null)"><mat-icon>close</mat-icon></button>
          </div>
        </div>
        @if (r.errors.length && !r.rows.length) { <ul class="file-errors">@for (e of r.errors; track $index) { <li>{{ e }}</li> }</ul> }
        <div class="gx-filters"><mat-form-field subscriptSizing="dynamic"><mat-label>Show</mat-label>
          <mat-select [value]="rowFilter()" (valueChange)="rowFilter.set($event)">
            <mat-option value="all">All {{ r.rows.length }} rows</mat-option><mat-option value="failed">Rows with problems ({{ r.failed }})</mat-option><mat-option value="ok">Correct rows ({{ r.rows.length - r.failed }})</mat-option>
          </mat-select></mat-form-field></div>
        <div class="gx-scroll rows"><table class="gx-table">
          <thead><tr><th class="end">Line</th><th>Roll number</th><th>Candidate</th><th>Technology</th><th>Centre</th><th>Subjects</th><th>Result</th></tr></thead>
          <tbody>@for (row of shownRows(); track row.line) {
            <tr [class.failed]="row.status === 'failed'"><td class="end">{{ row.line }}</td><td>{{ row.rollNumber }}</td><td>{{ row.candidateName }}<div class="gx-muted gx-small">{{ row.registrationNumber }}</div></td>
              <td>{{ row.technologyCode }}</td><td>{{ row.centre ?? '–' }}</td><td>{{ row.subjectCodes ?? 'All' }}</td>
              <td><gx-record-status [status]="row.status === 'failed' ? 'notImported' : row.status" />@if (row.problem) { <div class="gx-small problem">{{ row.problem }}</div> }</td></tr>
          } @empty { <tr><td colspan="7" class="gx-muted">No rows to show.</td></tr> }</tbody>
        </table></div>
      </section>
    }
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
        <ng-template gxCell="centre" let-r>{{ r.centre ?? '–' }}</ng-template>
        <ng-template gxCell="subjects" let-r>{{ r.subjectCodes.length ? r.subjectCodes.join(', ') : 'All of the technology' }}</ng-template>
        <ng-template gxCell="actions" let-r>
          @if (!r.isRegistered && exam.value()?.canPlan) { <button *gxCan="P.candidatesManage" mat-icon-button type="button" [attr.aria-label]="'Remove ' + r.rollNumber" (click)="remove(r)"><mat-icon>delete</mat-icon></button> }
        </ng-template>
      </gx-data-table>
    </section>
  `,
  styles: `.options { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 16px; margin: -8px 0 16px; }
    .report { margin-bottom: 20px; } .bad { color: var(--gx-status-bad-text); font-weight: 600; } .file-errors { margin: 0 20px 12px; color: var(--gx-status-bad-text); }
    .rows { max-height: 420px; } tr.failed td { background: var(--gx-error-bg); } .problem { color: var(--gx-status-bad-text); margin-top: 4px; max-width: 360px; }
    .problems, .note { margin-bottom: 20px; } .problems { justify-content: space-between; } ul { margin: 6px 0 0; padding-left: 18px; max-height: 240px; overflow: auto; }`,
})
export class OfficialRollNumbers {
  private readonly api = inject(ExaminationsApi);
  private readonly dialogs = inject(DialogService);
  private readonly notify = inject(NotificationService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly P = Permissions;
  protected readonly busy = signal(false);
  protected readonly problems = signal<{ heading: string; lines: string[] } | null>(null);
  protected readonly validOnly = signal(false);
  protected readonly imported = signal<ImportResult | null>(null);
  protected readonly rowFilter = signal<'all' | 'failed' | 'ok'>('all');
  protected readonly shownRows = computed(() => {
    const rows = this.imported()?.rows ?? [], filter = this.rowFilter();
    return filter === 'all' ? rows : rows.filter(r => (r.status === 'failed') === (filter === 'failed'));
  });
  private readonly examination = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly exam = { value: computed(() => this.examination.hasValue() ? this.examination.value() : undefined) };
  protected readonly list = new PagedList<OfficialRollNumber>(q => this.api.officialList(this.id(), q));
  protected readonly columns: Column[] = [
    { key: 'rollNumber', label: 'Roll number' }, { key: 'registrationNumber', label: 'Registration number' }, { key: 'candidateName', label: 'Candidate' },
    { key: 'fatherName', label: 'Father’s name' }, { key: 'technology', label: 'Technology' }, { key: 'centre', label: 'Centre' }, { key: 'subjects', label: 'Subjects' },
    { key: 'status', label: 'Status' }, { key: 'actions', label: '', align: 'end' },
  ];

  protected upload(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = ''; // so the same file can be chosen again after a correction
    if (!file) return;
    this.start();
    this.api.importOfficialList(this.id(), file, this.validOnly()).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: r => {
        this.imported.set(r);
        this.rowFilter.set(r.failed ? 'failed' : 'all');
        if (!r.saved) return;
        this.notify.success(`Imported: ${r.added} added, ${r.updated} updated, ${r.unchanged} unchanged.`);
        this.list.reload();
      },
      error: () => undefined, // already shown by the interceptor
    });
  }

  protected registerAll(): void {
    this.dialogs.confirm({ title: 'Register everyone on the list?', message: 'Everyone not registered yet is registered for the subjects they are entered for, or all subjects of their technology when none are listed. Missing candidate records are created from the official list. Each candidate is linked to the shared paper of each subject.', confirm: 'Register everyone' })
      .pipe(switchMap(() => { this.start(); return this.api.registerOfficial(this.id()).pipe(finalize(() => this.busy.set(false))); })).subscribe({
        next: r => {
          this.notify.success((r.registered === 1 ? '1 candidate registered.' : `${r.registered} candidates registered.`) + (r.subjectsAdded ? ` ${r.subjectsAdded} subjects added.` : ''));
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

  private start(): void { this.busy.set(true); this.problems.set(null); this.imported.set(null); }

  /** The rows with problems, as a CSV with the same columns plus the problem, ready to correct and import again. */
  protected downloadFailed(r: ImportResult): void {
    const cell = (v: string | number | null) => { const s = String(v ?? ''); return /[",\r\n]/.test(s) || /^[=+\-@]/.test(s) ? `"${(/^[=+\-@]/.test(s) ? "'" : '') + s.replace(/"/g, '""')}"` : s; };
    const header = ['RollNumber', 'RegistrationNumber', 'CandidateName', 'FatherName', 'TechnologyCode', 'Centre', 'SubjectCodes', 'Problem'];
    const lines = r.rows.filter(x => x.status === 'failed').map((x: ImportRow) =>
      [x.rollNumber, x.registrationNumber, x.candidateName, x.fatherName, x.technologyCode, x.centre, x.subjectCodes, x.problem].map(cell).join(','));
    const url = URL.createObjectURL(new Blob(['\ufeff' + [header.join(','), ...lines].join('\r\n')], { type: 'text/csv;charset=utf-8' }));
    const link = Object.assign(document.createElement('a'), { href: url, download: 'roll-numbers-to-correct.csv' });
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}
