import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatIcon } from '@angular/material/icon';
import { finalize } from 'rxjs';
import { UsersApi } from '../../core/api/api.services';
import { PermissionChoice } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { StateMessage } from '../../shared/state-message';

/** Groups permissions by module, keeping the order the server gives. */
export function byModule(choices: PermissionChoice[]): { module: string; items: PermissionChoice[] }[] {
  const groups = new Map<string, PermissionChoice[]>();
  for (const c of choices) groups.set(c.module, [...(groups.get(c.module) ?? []), c]);
  return [...groups].map(([module, items]) => ({ module, items }));
}

/**
 * What an Exam Admin may do (user decision, 2026-12-30). A Super Admin ticks modules and operations; approvals and account
 * management are never offered. Others see the choices read-only.
 */
@Component({
  selector: 'gx-user-permissions',
  imports: [MatCheckbox, MatButtonModule, MatIcon, StateMessage],
  template: `
    <div class="head">
      <div><h2>What this Exam Admin may do</h2>
        <p class="gx-muted gx-small">Tick the modules and operations this person may use. Approvals, users and roles always stay with Super Admins. Changes apply at once.</p></div>
      @if (canEdit() && data()?.applies) {
        <div class="gx-row">
          <button mat-button type="button" (click)="setAll(false)" [disabled]="busy()">Clear all</button>
          <button mat-button type="button" (click)="setAll(true)" [disabled]="busy()">Tick all</button>
          <button mat-flat-button type="button" (click)="save()" [disabled]="busy() || !dirty()"><mat-icon>save</mat-icon>Save permissions</button>
        </div>
      }
    </div>
    @if (permissions.error()) { <gx-state icon="cloud_off" heading="Permissions could not be loaded" [message]="message()" [retryable]="true" (retry)="permissions.reload()" /> }
    @else if (data(); as d) {
      @if (!d.applies) { <p class="gx-alert info"><span>{{ d.note }}</span></p> }
      @else {
        <div class="groups">
          @for (g of groups(); track g.module) {
            <fieldset>
              <legend>{{ g.module }}</legend>
              @for (c of g.items; track c.code) {
                <mat-checkbox [checked]="ticked().has(c.code)" [disabled]="c.alwaysOn || !canEdit() || busy()" (change)="toggle(c.code, $event.checked)">
                  <span class="name">{{ c.name }}</span>@if (c.alwaysOn) { <span class="gx-muted gx-small"> (always on)</span> }
                  <span class="gx-muted gx-small desc">{{ c.description }}</span>
                </mat-checkbox>
              }
            </fieldset>
          }
        </div>
      }
    } @else { <gx-state icon="hourglass_empty" heading="Loading…" /> }
  `,
  styles: `
    :host { display: block; padding: 16px 20px 20px; }
    .head { display: flex; justify-content: space-between; gap: 12px; flex-wrap: wrap; align-items: flex-start; margin-bottom: 12px; }
    h2 { margin: 0; }
    .groups { display: grid; grid-template-columns: repeat(auto-fill, minmax(280px, 1fr)); gap: 14px; }
    fieldset { border: 1px solid var(--gx-line); border-radius: var(--gx-radius); padding: 8px 12px 10px; margin: 0; display: grid; gap: 2px; }
    legend { font-weight: 600; padding: 0 6px; }
    .name { font-weight: 550; }
    .desc { display: block; line-height: 1.35; }
  `,
})
export class UserPermissionsCard {
  private readonly api = inject(UsersApi);
  private readonly auth = inject(AuthService);
  private readonly notify = inject(NotificationService);
  readonly userId = input.required<number>();

  protected readonly canEdit = computed(() => this.auth.can(Permissions.usersManagePermissions) && this.userId() !== this.auth.user()?.id);
  protected readonly permissions = rxResource({ params: () => this.userId(), stream: ({ params }) => this.api.permissions(params) });
  protected readonly data = computed(() => this.permissions.hasValue() ? this.permissions.value() : undefined);
  protected readonly groups = computed(() => byModule(this.data()?.choices ?? []));
  protected readonly ticked = signal(new Set<string>());
  private readonly saved = signal(new Set<string>());
  protected readonly dirty = computed(() => this.ticked().size !== this.saved().size || [...this.ticked()].some(c => !this.saved().has(c)));
  protected readonly busy = signal(false);
  protected readonly message = computed(() => ApiError.from(this.permissions.error()).message);

  constructor() {
    effect(() => {
      const granted = new Set((this.data()?.choices ?? []).filter(c => c.granted).map(c => c.code));
      this.ticked.set(granted);
      this.saved.set(new Set(granted));
    });
  }

  protected toggle(code: string, on: boolean): void {
    const next = new Set(this.ticked());
    if (on) next.add(code); else next.delete(code);
    this.ticked.set(next);
  }

  protected setAll(on: boolean): void {
    const choices = this.data()?.choices ?? [];
    this.ticked.set(new Set(choices.filter(c => on || c.alwaysOn).map(c => c.code)));
  }

  protected save(): void {
    this.busy.set(true);
    this.api.setPermissions(this.userId(), [...this.ticked()]).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => { this.notify.success('Permissions saved. They apply from the next action this person takes.'); this.permissions.reload(); },
      error: (e: unknown) => this.notify.error(ApiError.from(e).message),
    });
  }
}
