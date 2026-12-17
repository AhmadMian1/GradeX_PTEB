import { Component, inject, model } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatCheckbox } from '@angular/material/checkbox';
import { catchError, of } from 'rxjs';
import { RolesApi } from '../../core/api/api.services';

@Component({
  selector: 'gx-role-picker', imports: [MatCheckbox],
  template: `
    <fieldset><legend>Roles</legend>
      @for (role of options(); track role.id) {
        <mat-checkbox [checked]="selected().includes(role.id)" [disabled]="!role.canAssign" (change)="toggle(role.id, $event.checked)">
          {{ role.name }} @if (!role.canAssign) { <span class="gx-muted gx-small">(needs higher privileges)</span> }
        </mat-checkbox>
      }
    </fieldset>
  `,
  styles: `fieldset { border: 1px solid var(--gx-line); border-radius: var(--gx-radius); padding: 6px 12px 10px; display: grid; grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); } legend { padding: 0 6px; font-size: 13px; color: var(--gx-muted); }`,
})
export class RolePicker {
  readonly selected = model<number[]>([]);
  protected readonly options = toSignal(inject(RolesApi).options().pipe(catchError(() => of([]))), { initialValue: [] });
  protected toggle(id: number, on: boolean): void {
    this.selected.update(ids => on ? [...ids, id] : ids.filter(i => i !== id));
  }
}
