import { DecimalPipe } from '@angular/common';
import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { WorkflowStep } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Permission, Permissions } from '../../core/auth/permissions';
import { StatusChip, Tone } from '../../shared/status-chip';

interface StepLink { label: string; route: string; permissions: Permission[]; }

/** Where each step's work is done, for whoever may open it. */
const LINKS: Record<string, StepLink[]> = {
  papers: [
    { label: 'Upload question paper', route: '/paper-uploads', permissions: [Permissions.papersView] },
    { label: 'Answer keys and rubrics', route: '/papers', permissions: [Permissions.papersView] },
  ],
  scanning: [
    { label: 'Scanning batches', route: '/scanning/batches', permissions: [Permissions.scanningView] },
    { label: 'Answer books', route: '/scanning/answer-books', permissions: [Permissions.scanningView] },
  ],
  evaluation: [
    { label: 'AI evaluation', route: '/evaluations', permissions: [Permissions.evaluationsView] },
    { label: 'Physical Control approval', route: '/marking', permissions: [Permissions.evaluationsMark] },
  ],
};

/** The three steps of the examination workflow, in order, with the figures the person may see. */
@Component({
  selector: 'gx-workflow-steps',
  imports: [DecimalPipe, RouterLink, MatButtonModule, MatIcon, StatusChip],
  template: `
    <section class="gx-card" aria-labelledby="start-here">
      <div class="head"><h2 id="start-here">Start here</h2><span class="gx-muted gx-small">Each step needs the one before it.</span></div>
      <ol>
        @for (s of steps(); track s.key) {
          <li>
            <span class="number" aria-hidden="true">{{ s.number }}</span>
            <div class="body">
              <h3>Step {{ s.number }}. {{ s.title }}</h3>
              <p class="gx-muted gx-small">{{ s.description }}</p>
              @if (s.figures; as figures) {
                <ul class="figures">@for (f of figures; track f.label) { <li><gx-status [tone]="tone(f.tone)">{{ f.value | number }}</gx-status> {{ f.label }}</li> }</ul>
              } @else { <p class="gx-muted gx-small">Another person does this step.</p> }
              <div class="links">@for (l of links(s.key); track l.route) {
                <a mat-stroked-button [routerLink]="l.route">{{ l.label }}<mat-icon iconPositionEnd>arrow_forward</mat-icon></a> }</div>
            </div>
          </li>
        }
      </ol>
    </section>
  `,
  styles: `
    .head { display: flex; justify-content: space-between; align-items: center; gap: 12px; flex-wrap: wrap; padding: 12px 20px; min-height: 60px; }
    h2 { margin: 0; } h3 { margin: 0 0 4px; font-size: 15px; font-weight: 600; } p { margin: 0; }
    ol { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: repeat(auto-fit, minmax(280px, 1fr)); border-top: 1px solid var(--gx-line); }
    ol > li { display: flex; gap: 14px; padding: 18px 20px; border-left: 1px solid var(--gx-line); }
    ol > li:first-child { border-left: 0; }
    .number { flex: none; width: 32px; height: 32px; border-radius: 50%; display: grid; place-items: center; font-weight: 700;
      background: var(--gx-tangerine); color: var(--gx-accent-text); }
    .body { display: grid; gap: 10px; min-width: 0; align-content: start; }
    .figures { list-style: none; margin: 0; padding: 0; display: grid; gap: 6px; font-size: 14px; }
    .figures gx-status { min-width: 52px; justify-content: flex-start; font-variant-numeric: tabular-nums; margin-right: 6px; }
    .links { display: flex; gap: 8px; flex-wrap: wrap; }
    @media (max-width: 900px) { ol > li { border-left: 0; border-top: 1px solid var(--gx-line); } ol > li:first-child { border-top: 0; } }
  `,
})
export class WorkflowSteps {
  private readonly auth = inject(AuthService);
  readonly steps = input.required<WorkflowStep[]>();

  protected tone(value: string): Tone { return (['good', 'warn', 'bad', 'info'] as const).find(t => t === value) ?? 'neutral'; }
  protected links(key: string): StepLink[] { return (LINKS[key] ?? []).filter(l => this.auth.can(...l.permissions)); }
}
