import { Component, OnDestroy, computed, effect, inject, input, linkedSignal, numberAttribute, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { finalize, forkJoin } from 'rxjs';
import { RolesApi } from '../../core/api/api.services';
import { PermissionInfo } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Permissions } from '../../core/auth/permissions';
import { ApiError } from '../../core/http/api-error';
import { NotificationService } from '../../core/ui/notification.service';
import { BreadcrumbService } from '../../layout/breadcrumbs';
import { Can } from '../../shared/can.directive';
import { PageHeader } from '../../shared/page-header';
import { StateMessage } from '../../shared/state-message';
import { StatusChip } from '../../shared/status-chip';
import { RoleFormDialog } from './role-form-dialog';

const SUPER_ADMIN_ID = 1;

@Component({
  selector: 'gx-role-detail',
  imports: [PageHeader, StateMessage, StatusChip, Can, RouterLink, MatButtonModule, MatCheckbox, MatIcon],
  template: `
    @if (errorText(); as message) {
      <div class="gx-card"><gx-state icon="shield" heading="This role could not be opened" [message]="message" [retryable]="true" (retry)="data.reload()" /></div>
    } @else if (data.value(); as d) {
      <gx-page-header [heading]="d.role.name" [description]="d.role.description ?? ''">
        <button *gxCan="P.rolesManage" mat-stroked-button type="button" (click)="edit()"><mat-icon>edit</mat-icon>Edit role</button>
      </gx-page-header>
      <div class="gx-stack">
        <div class="gx-row">
          <gx-status [tone]="d.role.isActive ? 'good' : 'neutral'">{{ d.role.isActive ? 'Active' : 'Inactive' }}</gx-status>
          <span class="gx-muted">{{ d.role.isSystem ? 'System role' : 'Custom role' }}</span>
          <a routerLink="/users" [queryParams]="{ roleId: d.role.id }">{{ d.role.userCount }} {{ d.role.userCount === 1 ? 'user' : 'users' }}</a>
        </div>
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        @if (d.role.id === superAdminId) { <p class="gx-alert info">Super Admin always holds every permission, so the system can never be locked out.</p> }
        <section class="gx-card">
          @for (group of groups(); track group.module) {
            <fieldset>
              <legend>{{ group.module }}</legend>
              @for (p of group.items; track p.code) {
                <mat-checkbox [checked]="selected().has(p.code)" [disabled]="!editable() || p.superAdminOnly" (change)="toggle(p.code, $event.checked)"><span class="name">{{ p.name }}</span><span class="gx-muted gx-small">{{ p.description }}{{ p.superAdminOnly ? ' Super Admin only.' : '' }}</span></mat-checkbox>
              }
            </fieldset>
          }
        </section>
        @if (editable()) {
          <div class="gx-row save">
            <button mat-flat-button type="button" [disabled]="!dirty() || busy()" (click)="save()">Save permissions</button>
            <button mat-button type="button" [disabled]="!dirty()" (click)="reset()">Discard changes</button>
            @if (dirty()) { <span class="gx-muted" role="status">You have unsaved changes.</span> }
          </div>
        }
      </div>
    } @else { <div class="gx-card"><gx-state icon="hourglass_empty" heading="Loading…" /></div> }
  `,
  styles: `
    fieldset { border: 0; border-top: 1px solid var(--gx-line); margin: 0; padding: 16px 20px; display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 4px 20px; }
    fieldset:first-child { border-top: 0; }
    legend { float: left; grid-column: 1 / -1; padding: 0; font-weight: 650; }
    .name { display: block; }
    .save { position: sticky; bottom: 0; background: var(--gx-bg); padding: 12px 0; }
  `,
})
export class RoleDetailPage implements OnDestroy {
  private readonly api = inject(RolesApi);
  private readonly auth = inject(AuthService);
  private readonly dialog = inject(MatDialog);
  private readonly notify = inject(NotificationService);
  private readonly breadcrumb = inject(BreadcrumbService);
  readonly id = input.required({ transform: numberAttribute });

  protected readonly P = Permissions;
  protected readonly superAdminId = SUPER_ADMIN_ID;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly data = rxResource({
    params: () => this.id(), stream: ({ params }) => forkJoin({ role: this.api.get(params), permissions: this.api.permissions() }),
  });
  protected readonly errorText = computed(() => this.data.error() ? ApiError.from(this.data.error()).message : null);
  private readonly saved = computed(() => new Set(this.data.hasValue() ? this.data.value().role.permissions : []));
  protected readonly selected = linkedSignal(() => new Set(this.saved()));
  protected readonly dirty = computed(() => this.selected().size !== this.saved().size || [...this.selected()].some(p => !this.saved().has(p)));
  protected readonly editable = computed(() => this.id() !== SUPER_ADMIN_ID && this.auth.can(Permissions.rolesManagePermissions));
  protected readonly groups = computed(() => {
    const groups = new Map<string, PermissionInfo[]>();
    for (const p of this.data.hasValue() ? this.data.value().permissions : []) groups.set(p.module, [...(groups.get(p.module) ?? []), p]);
    return [...groups].map(([module, items]) => ({ module, items }));
  });

  constructor() {
    effect(() => this.breadcrumb.current.set(this.data.hasValue() ? this.data.value().role.name : null));
  }
  ngOnDestroy(): void { this.breadcrumb.current.set(null); }

  protected toggle(code: string, on: boolean): void {
    this.selected.update(current => { const next = new Set(current); if (on) next.add(code); else next.delete(code); return next; });
  }
  protected reset(): void { this.selected.set(new Set(this.saved())); this.error.set(null); }

  protected edit(): void {
    this.dialog.open(RoleFormDialog, { data: { role: this.data.value()?.role }, width: '480px' }).afterClosed()
      .subscribe(saved => { if (saved) { this.notify.success('Changes saved.'); this.data.reload(); } });
  }

  protected save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.setPermissions(this.id(), [...this.selected()]).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => { this.notify.success('Permissions saved. They apply to each user’s next action.'); this.data.reload(); },
      error: (e: unknown) => this.error.set(ApiError.from(e).message),
    });
  }
}
