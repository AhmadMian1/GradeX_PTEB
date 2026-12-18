import { DOCUMENT } from '@angular/common';
import { Injectable, inject, signal } from '@angular/core';

export type AppTheme = 'light' | 'dark';

const STORAGE_KEY = 'gradex-theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly root = inject(DOCUMENT).documentElement;
  readonly theme = signal<AppTheme>(this.readTheme());

  constructor() {
    this.apply(this.theme());
  }

  toggle(): void {
    this.setTheme(this.theme() === 'light' ? 'dark' : 'light');
  }

  setTheme(theme: AppTheme): void {
    this.theme.set(theme);
    this.apply(theme);
    this.root.ownerDocument.defaultView?.localStorage.setItem(STORAGE_KEY, theme);
  }

  private readTheme(): AppTheme {
    return this.root.ownerDocument.defaultView?.localStorage.getItem(STORAGE_KEY) === 'dark' ? 'dark' : 'light';
  }

  private apply(theme: AppTheme): void {
    this.root.dataset['theme'] = theme;
    this.root.style.colorScheme = theme;
  }
}
