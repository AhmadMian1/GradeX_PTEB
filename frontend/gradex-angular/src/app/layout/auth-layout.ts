import { Component, inject } from '@angular/core';
import { MatProgressBar } from '@angular/material/progress-bar';
import { RouterOutlet } from '@angular/router';
import { LoadingService } from '../core/ui/loading.service';

@Component({
  selector: 'gx-auth-layout',
  imports: [RouterOutlet, MatProgressBar],
  template: `
    <aside>
      <div class="brand"><img src="pbte-logo.png" alt="Punjab Board of Technical Education, Lahore" width="112" height="112">GradeX</div>
      <div>
        <p class="lead">Examination evaluation for technical education in Punjab.</p>
        <p class="sub">Answer books are read with AI assistance. Marks are always decided by the authorised examiner.</p>
      </div>
      <p class="board">Punjab Board of Technical Education, Lahore</p>
    </aside>
    <main>
      @if (loading.isLoading()) { <mat-progress-bar mode="indeterminate" aria-label="Loading" /> }
      <div class="panel"><router-outlet /></div>
    </main>
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(320px, 5fr) 7fr; min-height: 100vh; }
    aside { background: var(--gx-brand); color: #fff; padding: 40px; display: flex; flex-direction: column; justify-content: space-between; gap: 32px; border-right: 4px solid var(--gx-gold); }
    .brand { display: flex; align-items: center; gap: 18px; font-size: 30px; font-weight: 700; }
    .brand img { background: #fff; border-radius: 16px; padding: 8px; }
    .lead { font-size: 30px; line-height: 1.2; font-weight: 600; letter-spacing: -0.015em; max-width: 16em; text-wrap: balance; }
    .sub { color: #cfe0d7; margin-top: 16px; max-width: 34em; }
    .board { color: #cfe0d7; font-size: 14px; }
    main { position: relative; display: grid; place-items: center; padding: 32px 20px; }
    mat-progress-bar { position: absolute; top: 0; left: 0; }
    .panel { width: 100%; max-width: 420px; }
    @media (max-width: 860px) {
      :host { grid-template-columns: 1fr; grid-template-rows: auto 1fr; }
      .brand { font-size: 20px; } .brand img { width: 56px; height: 56px; padding: 4px; border-radius: 10px; }
      aside { padding: 16px 20px; border-right: 0; border-bottom: 4px solid var(--gx-gold); }
      aside > :not(.brand) { display: none; }
      main { place-items: start center; }
    }
  `,
})
export class AuthLayout {
  protected readonly loading = inject(LoadingService);
}
