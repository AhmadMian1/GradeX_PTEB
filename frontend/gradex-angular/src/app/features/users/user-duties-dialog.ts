import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { finalize } from 'rxjs';
import { UsersApi } from '../../core/api/api.services';
import { Duty, DutyOption, UserDetail } from '../../core/api/models';
import { ApiError } from '../../core/http/api-error';

/** A Super Admin ticks what an Exam Admin is responsible for. The duties are loaded when the dialog opens. */
@Component({
  selector: 'gx-user-duties-dialog', imports: [MatDialogModule, MatButtonModule, MatCheckbox],
  template: `
    <h2 mat-dialog-title>Duties for {{ user.fullName }}</h2>
    <mat-dialog-content class="gx-form">
      @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
      <p class="gx-muted">Each duty gives a fixed set of permissions. Nobody may approve work they did themselves, whatever duties they hold.</p>
      @for (d of options(); track d.duty) {
        <div class="duty">
          <mat-checkbox [checked]="selected().includes(d.duty)" (change)="toggle(d.duty, $event.checked)">{{ d.name }}</mat-checkbox>
          <p class="gx-muted gx-small">{{ d.description }}</p>
        </div>
      } @empty { @if (!error()) { <p class="gx-muted">Loading…</p> } }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close type="button">Cancel</button>
      <button mat-flat-button type="button" [disabled]="busy() || !options().length" (click)="save()">Save duties</button>
    </mat-dialog-actions>
  `,
  styles: `.duty { display: grid; gap: 0; } .duty p { margin: -6px 0 6px 40px; max-width: 60ch; }`,
})
export class UserDutiesDialog {
  private readonly api = inject(UsersApi);
  private readonly dialog = inject(MatDialogRef);
  protected readonly user = inject<UserDetail>(MAT_DIALOG_DATA);
  protected readonly options = signal<DutyOption[]>([]);
  protected readonly selected = signal<Duty[]>([...this.user.duties]);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.api.duties().subscribe({ next: d => this.options.set(d), error: (e: unknown) => this.error.set(ApiError.from(e).message) });
  }

  protected toggle(duty: Duty, on: boolean): void {
    this.selected.update(list => on ? [...list.filter(d => d !== duty), duty] : list.filter(d => d !== duty));
  }

  protected save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.setDuties(this.user.id, this.selected()).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => this.dialog.close(true), error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }
}
