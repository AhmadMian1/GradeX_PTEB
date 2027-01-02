import { Component, computed, inject, output } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../core/auth/auth.service';
import { Permission, Permissions as P } from '../core/auth/permissions';

interface NavItem { label: string; icon: string; link: string; /** Any one of these is enough. */ needs?: Permission[]; }

/** Later phases add their screens here. */
const NAVIGATION: { heading: string; items: NavItem[] }[] = [
  { heading: 'Overview', items: [{ label: 'Dashboard', icon: 'space_dashboard', link: '/dashboard', needs: [P.dashboardView] }] },
  {
    heading: 'Answer checking', items: [
      { label: 'Check an answer book', icon: 'add_task', link: '/checking/new', needs: [P.checkingUpload] },
      { label: 'Answer books', icon: 'fact_check', link: '/checking', needs: [P.checkingView] },
      { label: 'Ready for AI checking', icon: 'smart_toy', link: '/checking/ready', needs: [P.checkingView] },
      { label: 'Approve checked marks', icon: 'verified', link: '/checking/approvals', needs: [P.evaluationsApprove] },
    ],
  },
  {
    heading: 'Front page scanning', items: [
      { label: 'Scan a front page', icon: 'document_scanner', link: '/front-pages/scan', needs: [P.frontPagesScan] },
      { label: 'Front pages', icon: 'contact_page', link: '/front-pages', needs: [P.frontPagesView] },
    ],
  },
  {
    heading: 'Examinations', items: [
      { label: 'Examinations', icon: 'event_note', link: '/examinations', needs: [P.examinationsView] },
    ],
  },
  {
    heading: 'Question paper & answer key', items: [
      { label: 'Upload question paper', icon: 'document_scanner', link: '/paper-uploads', needs: [P.papersView] },
      { label: 'Papers, keys & rubrics', icon: 'description', link: '/papers', needs: [P.papersView] },
      { label: 'Approvals', icon: 'verified', link: '/approvals', needs: [P.papersApprove, P.answerKeysApprove, P.rubricsApprove] },
    ],
  },
  {
    heading: 'Answer book scanning', items: [
      { label: 'Scanning dashboard', icon: 'monitoring', link: '/scanning/dashboard', needs: [P.scanningView] },
      { label: 'Scanning batches', icon: 'inventory_2', link: '/scanning/batches', needs: [P.scanningView] },
      { label: 'Answer books', icon: 'auto_stories', link: '/scanning/answer-books', needs: [P.scanningView] },
      { label: 'Exceptions', icon: 'report', link: '/scanning/exceptions', needs: [P.scanningView] },
      { label: 'Answer book approval', icon: 'verified_user', link: '/scanning/approval', needs: [P.answerBooksApprove] },
      { label: 'Ready for AI evaluation', icon: 'smart_toy', link: '/scanning/ready', needs: [P.scanningView] },
      { label: 'Barcode inventory', icon: 'qr_code_2', link: '/scanning/barcodes', needs: [P.scanningView, P.barcodeInventoryManage] },
    ],
  },
  {
    heading: 'Evaluation', items: [
      { label: 'AI evaluation', icon: 'psychology', link: '/evaluations', needs: [P.evaluationsView] },
      { label: 'Physical Control approval', icon: 'grading', link: '/marking', needs: [P.evaluationsMark] },
    ],
  },
  {
    heading: 'Results', items: [
      { label: 'Approved subject marks', icon: 'fact_check', link: '/results/subject-marks', needs: [P.resultsView] },
      { label: 'Result compilation', icon: 'calculate', link: '/results', needs: [P.resultsView] },
    ],
  },
  {
    heading: 'Candidates', items: [
      { label: 'Candidates', icon: 'badge', link: '/candidates', needs: [P.candidatesView] },
      { label: 'Registrations', icon: 'how_to_reg', link: '/registrations', needs: [P.candidatesView] },
    ],
  },
  {
    heading: 'Academic setup', items: [
      { label: 'Sessions', icon: 'date_range', link: '/sessions', needs: [P.academicsView] },
      { label: 'Technologies & trades', icon: 'engineering', link: '/technologies', needs: [P.academicsView] },
      { label: 'Subjects', icon: 'menu_book', link: '/subjects', needs: [P.academicsView] },
    ],
  },
  {
    heading: 'Administration', items: [
      { label: 'Users', icon: 'group', link: '/users', needs: [P.usersView] },
      { label: 'Roles & permissions', icon: 'admin_panel_settings', link: '/roles', needs: [P.rolesView] },
      { label: 'Audit log', icon: 'history', link: '/audit-logs', needs: [P.auditLogsView] },
    ],
  },
  { heading: 'Personal', items: [{ label: 'My account', icon: 'manage_accounts', link: '/account' }] },
];

@Component({
  selector: 'gx-sidebar',
  imports: [RouterLink, RouterLinkActive, MatIcon],
  template: `
    <a class="brand" routerLink="/" (click)="navigated.emit()"><img src="pbte-logo.png" alt="" width="44" height="44"><span>GradeX<small>PBTE Lahore</small></span></a>
    <nav aria-label="Main">
      @for (group of groups(); track group.heading) {
        <h2>{{ group.heading }}</h2>
        @for (item of group.items; track item.link) {
          <a class="item" [routerLink]="item.link" routerLinkActive="active" ariaCurrentWhenActive="page" (click)="navigated.emit()">
            <mat-icon>{{ item.icon }}</mat-icon>{{ item.label }}
          </a>
        }
      }
    </nav>
  `,
  styles: `
    :host { display: block; color: var(--gx-sidebar-text); }
    .brand { display: flex; align-items: center; gap: 12px; height: 60px; padding: 0 16px; color: #fff; text-decoration: none; font-weight: 700; font-size: 18px; line-height: 1.15; border-bottom: 1px solid var(--gx-sidebar-border); }
    .brand img { background: #fff; border-radius: 8px; padding: 2px; }
    .brand small { display: block; color: var(--gx-sidebar-muted); font-size: 12px; font-weight: 400; }
    nav { padding: 8px 12px 24px; }
    h2 { font-size: 12px; font-weight: 600; color: var(--gx-sidebar-muted); margin: 18px 10px 6px; }
    .item { display: flex; align-items: center; gap: 12px; min-height: 42px; padding: 0 10px; border-radius: 6px; color: var(--gx-sidebar-text); text-decoration: none; font-size: 14.5px; }
    .item:hover { background: var(--gx-sidebar-hover); }
    .item.active { background: var(--gx-sidebar-active); color: #fff; font-weight: 600; }
    .item.active mat-icon { color: var(--gx-sidebar-active-icon); }
    mat-icon { font-size: 21px; width: 21px; height: 21px; color: var(--gx-sidebar-muted); }
  `,
})
export class Sidebar {
  private readonly auth = inject(AuthService);
  readonly navigated = output<void>();
  protected readonly groups = computed(() => NAVIGATION
    .map(g => ({ ...g, items: g.items.filter(i => !i.needs || this.auth.can(...i.needs)) }))
    .filter(g => g.items.length > 0));
}
