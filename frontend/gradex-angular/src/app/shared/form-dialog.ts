import { TextFieldModule } from '@angular/cdk/text-field';
import { Component, Injectable, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggle } from '@angular/material/slide-toggle';
import { Observable, filter, finalize, map } from 'rxjs';
import { showErrorsOn } from '../core/http/api-error';

export type FormValues = Record<string, any>;
export interface FieldOption { value: unknown; label: string; }
export interface Field {
  key: string;
  label: string;
  /** `lines` edits a list of strings, one per line. */
  type?: 'text' | 'textarea' | 'number' | 'date' | 'time' | 'select' | 'multiselect' | 'toggle' | 'lines';
  value?: unknown;
  required?: boolean;
  disabled?: boolean;
  hint?: string;
  /** Shown when the browser-side checks fail. */
  error?: string;
  maxLength?: number;
  min?: number;
  max?: number;
  /** A function is evaluated again whenever another field changes. */
  options?: FieldOption[] | ((values: FormValues) => FieldOption[]);
}
export interface FormDialogOptions {
  title: string;
  submit: string;
  note?: string;
  fields: Field[];
  save: (values: FormValues) => Observable<unknown>;
  width?: string;
}

/** Turns what the inputs hold into what the API expects. */
export function toApiValue(field: Field, raw: unknown): unknown {
  if (field.type === 'lines') return String(raw ?? '').split('\n').map(line => line.trim()).filter(Boolean);
  if (field.type === 'toggle' || field.type === 'multiselect') return raw;
  if (raw === '' || raw === null || raw === undefined) return null;
  if (field.type === 'number') return Number(raw);
  if (field.type === 'time') return `${String(raw).slice(0, 5)}:00`;
  return typeof raw === 'string' ? raw.trim() || null : raw;
}

function toInputValue(field: Field): unknown {
  if (field.type === 'lines') return ((field.value as string[] | undefined) ?? []).join('\n');
  if (field.type === 'toggle') return field.value ?? false;
  if (field.type === 'multiselect') return field.value ?? [];
  if (field.type === 'time') return String(field.value ?? '').slice(0, 5);
  return field.value ?? (field.type === 'select' ? null : '');
}

/** A form described by data: renders the fields, saves, and shows server messages next to them. */
@Component({
  selector: 'gx-form-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInput, MatSelectModule, MatSlideToggle, MatButtonModule, TextFieldModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="gx-form">
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        @if (data.note) { <p class="gx-muted">{{ data.note }}</p> }
        @for (f of data.fields; track f.key) {
          @if (f.type === 'toggle') {
            <div class="toggle"><mat-slide-toggle [formControlName]="f.key">{{ f.label }}</mat-slide-toggle>@if (f.hint) { <p class="gx-muted gx-small">{{ f.hint }}</p> }</div>
          } @else {
            <mat-form-field subscriptSizing="dynamic">
              <mat-label>{{ f.label }}{{ f.required ? '' : ' (optional)' }}</mat-label>
              @switch (f.type ?? 'text') {
                @case ('textarea') { <textarea matInput [formControlName]="f.key" rows="3" cdkTextareaAutosize [attr.maxlength]="f.maxLength"></textarea> }
                @case ('lines') { <textarea matInput [formControlName]="f.key" rows="3" cdkTextareaAutosize placeholder="One per line"></textarea> }
                @case ('select') {
                  <mat-select [formControlName]="f.key">
                    @if (!f.required) { <mat-option [value]="null">None</mat-option> }
                    @for (o of options()[f.key]; track o.value) { <mat-option [value]="o.value">{{ o.label }}</mat-option> }
                  </mat-select>
                }
                @case ('multiselect') {
                  <mat-select [formControlName]="f.key" multiple>
                    @for (o of options()[f.key]; track o.value) { <mat-option [value]="o.value">{{ o.label }}</mat-option> }
                  </mat-select>
                }
                @default { <input matInput [type]="f.type ?? 'text'" [formControlName]="f.key" [attr.maxlength]="f.maxLength" [attr.min]="f.min" [attr.max]="f.max" step="any" autocomplete="off"> }
              }
              @if (hint(f); as text) { <mat-hint>{{ text }}</mat-hint> }
              <mat-error>{{ form.get(f.key)?.getError('server') ?? f.error ?? message(f) }}</mat-error>
            </mat-form-field>
          }
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button mat-dialog-close type="button">Cancel</button>
        <button mat-flat-button type="submit" [disabled]="busy()">{{ data.submit }}</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `mat-form-field { margin-bottom: 10px; } .toggle { padding: 4px 0 12px; } .toggle p { margin: 4px 0 0; }`,
})
export class FormDialog {
  protected readonly data = inject<FormDialogOptions>(MAT_DIALOG_DATA);
  private readonly dialog = inject(MatDialogRef);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = new FormGroup<Record<string, FormControl>>(Object.fromEntries(this.data.fields.map(f => {
    const validators: ValidatorFn[] = [];
    if (f.required) validators.push(Validators.required);
    if (f.required && (!f.type || f.type === 'text' || f.type === 'textarea')) validators.push(Validators.pattern(/\S/));
    if (f.min !== undefined) validators.push(Validators.min(f.min));
    if (f.max !== undefined) validators.push(Validators.max(f.max));
    return [f.key, new FormControl({ value: toInputValue(f), disabled: !!f.disabled }, validators)];
  })));
  private readonly values = toSignal(this.form.valueChanges.pipe(map(() => this.form.getRawValue())), { initialValue: this.form.getRawValue() });
  protected readonly options = computed<Record<string, FieldOption[]>>(() => Object.fromEntries(this.data.fields.map(f =>
    [f.key, typeof f.options === 'function' ? f.options(this.values()) : f.options ?? []])));

  protected hint(f: Field): string | undefined {
    const isChoice = f.type === 'select' || f.type === 'multiselect';
    return isChoice && this.options()[f.key].length === 0 ? 'There is nothing to choose yet.' : f.hint;
  }

  protected message(f: Field): string {
    if (f.min !== undefined && f.max !== undefined) return `Enter a number from ${f.min} to ${f.max}.`;
    if (f.min !== undefined) return `Enter a number of at least ${f.min}.`;
    return f.type === 'select' || f.type === 'multiselect' ? `Choose the ${f.label.toLowerCase()}.` : `Enter the ${f.label.toLowerCase()}.`;
  }

  protected save(): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    const raw = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.data.save(Object.fromEntries(this.data.fields.map(f => [f.key, toApiValue(f, raw[f.key])])))
      .pipe(finalize(() => this.busy.set(false))).subscribe({
        next: result => this.dialog.close(result ?? true),
        error: (e: unknown) => this.error.set(showErrorsOn(this.form, e)),
      });
  }
}

@Injectable({ providedIn: 'root' })
export class FormDialogs {
  private readonly dialog = inject(MatDialog);
  /** Emits the save result once, and completes silently if cancelled. */
  open<T = { id: number }>(options: FormDialogOptions): Observable<T> {
    return this.dialog.open(FormDialog, { data: options, width: options.width ?? '560px', maxWidth: '95vw' }).afterClosed().pipe(filter(result => !!result));
  }
}
