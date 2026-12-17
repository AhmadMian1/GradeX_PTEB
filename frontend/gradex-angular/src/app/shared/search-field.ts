import { Component, effect, inject, input, output, DestroyRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { debounceTime, distinctUntilChanged } from 'rxjs';

/** Search box that waits for a pause in typing. */
@Component({
  selector: 'gx-search',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInput, MatIcon],
  template: `<mat-form-field subscriptSizing="dynamic"><mat-label>{{ label() }}</mat-label><mat-icon matPrefix>search</mat-icon><input matInput type="search" maxlength="100" [formControl]="control"></mat-form-field>`,
  styles: `:host { display: block; } mat-form-field { width: 100% !important; }`,
})
export class SearchField {
  readonly label = input('Search');
  readonly value = input<string | undefined>('');
  readonly search = output<string>();
  protected readonly control = new FormControl('', { nonNullable: true });

  constructor() {
    effect(() => {
      const value = this.value() ?? '';
      if (value !== this.control.value.trim()) this.control.setValue(value, { emitEvent: false });
    });
    this.control.valueChanges.pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(inject(DestroyRef)))
      .subscribe(value => { if (value.trim() !== (this.value() ?? '')) this.search.emit(value.trim()); });
  }
}
