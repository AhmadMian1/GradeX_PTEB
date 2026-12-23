import { Component, ElementRef, inject } from '@angular/core';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { MatProgressBar } from '@angular/material/progress-bar';
import { RouterOutlet } from '@angular/router';
import { LoadingService } from '../core/ui/loading.service';

/** Frame of every page before sign-in. Its field and button styles are in src/auth-theme.scss. */
@Component({
  selector: 'gx-auth-layout',
  imports: [RouterOutlet, MatProgressBar],
  providers: [{ provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', floatLabel: 'always', hideRequiredMarker: true } }],
  template: `
    <aside (pointermove)="follow($event)">
      <div class="backdrop" aria-hidden="true"><i class="one"></i><i class="two"></i><div class="grid"></div><div class="glow"></div></div>
      <div class="brand"><img src="pbte-logo.png" alt="Punjab Board of Technical Education, Lahore" width="112" height="112">GradeX</div>
      <div class="about">
        <p class="lead">Examination evaluation for technical education in Punjab.</p>
        <p class="sub">Answer books are read with AI assistance. Marks become final only after Physical Examination Control approves them.</p>
      </div>
      <p class="board">Punjab Board of Technical Education, Lahore</p>
    </aside>
    <main>
      @if (loading.isLoading()) { <mat-progress-bar mode="indeterminate" aria-label="Loading" /> }
      <div class="panel"><router-outlet /></div>
    </main>
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(320px, 1fr) minmax(0, 1fr); min-height: 100vh; background: var(--gx-white); }
    aside { position: relative; isolation: isolate; overflow: hidden; background: var(--gx-brand); color: #fff; padding: 48px; display: flex; flex-direction: column; justify-content: space-between; gap: 32px; border-right: 4px solid var(--gx-tangerine); }
    .backdrop, .grid, .glow { position: absolute; inset: 0; } .backdrop { z-index: -1; pointer-events: none; }
    i { position: absolute; width: 130%; aspect-ratio: 1; border-radius: 50%; animation: drift 22s ease-in-out infinite alternate; }
    .one { top: -45%; left: -50%; background: radial-gradient(closest-side, rgb(255 255 255 / 13%), transparent); }
    .two { bottom: -60%; right: -60%; background: radial-gradient(closest-side, rgb(255 255 255 / 9%), transparent); animation-duration: 17s; animation-direction: alternate-reverse; }
    @keyframes drift { to { transform: translate(7%, 6%) scale(1.08); } }
    .grid { background-size: 48px 48px; background-image: linear-gradient(to right, rgb(255 255 255 / 5%) 1px, transparent 1px), linear-gradient(to bottom, rgb(255 255 255 / 5%) 1px, transparent 1px); mask-image: radial-gradient(ellipse 90% 90% at 50% 50%, #000 30%, transparent 100%); }
    .glow { opacity: 0; transition: opacity .35s; background: radial-gradient(420px circle at var(--x, 50%) var(--y, 50%), rgb(255 255 255 / 9%), transparent 70%); }
    aside:hover .glow { opacity: 1; }
    .brand { display: flex; align-items: center; gap: 18px; font-size: 30px; font-weight: 700; }
    .brand img { background: #fff; border-radius: 20px; padding: 8px; }
    .about::before { content: ''; display: block; width: 56px; height: 4px; border-radius: 2px; background: var(--gx-tangerine); margin-bottom: 24px; }
    .lead { font-size: 34px; line-height: 1.18; font-weight: 650; letter-spacing: -0.02em; max-width: 15em; text-wrap: balance; }
    .sub { color: #dbe9e2; margin-top: 16px; max-width: 34em; }
    .board { color: #dbe9e2; font-size: 14px; }
    main { position: relative; display: grid; place-items: center; padding: 40px 24px; }
    mat-progress-bar { position: absolute; top: 0; left: 0; }
    .panel { width: 100%; max-width: 420px; }
    @media (max-width: 860px) {
      :host { grid-template-columns: minmax(0, 1fr); grid-template-rows: auto 1fr; }
      aside { padding: 18px 20px; border-right: 0; border-bottom: 4px solid var(--gx-tangerine); }
      .about, .board { display: none; }
      .brand { font-size: 22px; gap: 14px; } .brand img { width: 60px; height: 60px; padding: 4px; border-radius: 12px; }
      main { place-items: start center; padding: 32px 20px; }
    }
    @media (prefers-reduced-motion: reduce) { i { animation: none; } }
  `,
})
export class AuthLayout {
  protected readonly loading = inject(LoadingService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  /** Moves the soft light on the emerald panel with the pointer. */
  protected follow(event: PointerEvent): void {
    const panel = (event.currentTarget as HTMLElement).getBoundingClientRect();
    this.host.style.setProperty('--x', `${event.clientX - panel.left}px`);
    this.host.style.setProperty('--y', `${event.clientY - panel.top}px`);
  }
}
