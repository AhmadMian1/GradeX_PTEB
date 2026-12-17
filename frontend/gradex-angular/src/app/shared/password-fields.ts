import { Component, computed, input, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { startWith, switchMap } from 'rxjs';

/** Mirrors PasswordRules.cs. */
const RULES = [
  { text: 'At least 10 characters', test: (p: string) => p.length >= 10 },
  { text: 'An uppercase and a lowercase letter', test: (p: string) => /\p{Lu}/u.test(p) && /\p{Ll}/u.test(p) },
  { text: 'A number', test: (p: string) => /\p{Nd}/u.test(p) },
  { text: 'A symbol, such as # or @', test: (p: string) => /[^\p{L}\p{Nd}]/u.test(p) },
];
const strong = (c: AbstractControl<string>): ValidationErrors | null => RULES.every(r => r.test(c.value)) ? null : { weak: true };
const matches = (c: AbstractControl<string>): ValidationErrors | null => c.value === c.parent?.get('newPassword')?.value ? null : { mismatch: true };

export type NewPasswordForm = FormGroup<{ newPassword: FormControl<string>; confirmPassword: FormControl<string> }>;

export function newPasswordForm(): NewPasswordForm {
  const form = new FormGroup({
    newPassword: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(128), strong] }),
    confirmPassword: new FormControl('', { nonNullable: true, validators: [Validators.required, matches] }),
  });
  form.controls.newPassword.valueChanges.subscribe(() => form.controls.confirmPassword.updateValueAndValidity());
  return form;
}

/** New password and confirmation, with the rules ticked off while typing. */
@Component({
  selector: 'gx-password-fields',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInput, MatIcon, MatButtonModule],
  template: `
    <div class="gx-form" [formGroup]="form()">
      <mat-form-field>
        <mat-label>New password</mat-label>
        <input matInput formControlName="newPassword" [type]="visible() ? 'text' : 'password'" autocomplete="new-password" aria-describedby="password-rules">
        <button mat-icon-button matSuffix type="button" (click)="visible.set(!visible())" [attr.aria-label]="visible() ? 'Hide password' : 'Show password'"><mat-icon>{{ visible() ? 'visibility_off' : 'visibility' }}</mat-icon></button>
        <mat-error>{{ form().controls.newPassword.getError('server') ?? 'This password does not meet every rule below.' }}</mat-error>
      </mat-form-field>
      <ul id="password-rules">
        @for (rule of rules(); track rule.text) { <li [class.met]="rule.met"><mat-icon aria-hidden="true">{{ rule.met ? 'check_circle' : 'radio_button_unchecked' }}</mat-icon>{{ rule.text }}</li> }
      </ul>
      <mat-form-field>
        <mat-label>Repeat new password</mat-label>
        <input matInput formControlName="confirmPassword" [type]="visible() ? 'text' : 'password'" autocomplete="new-password">
        <mat-error>The two passwords do not match.</mat-error>
      </mat-form-field>
    </div>
  `,
  styles: `
    ul { list-style: none; margin: -4px 0 12px; padding: 0; display: grid; gap: 3px; font-size: 13px; color: var(--gx-muted); }
    li { display: flex; gap: 8px; align-items: center; }
    li mat-icon { font-size: 17px; width: 17px; height: 17px; }
    .met, .met mat-icon { color: var(--gx-accent-text); }
  `,
})
export class PasswordFields {
  readonly form = input.required<NewPasswordForm>();
  protected readonly visible = signal(false);
  private readonly value = toSignal(toObservable(this.form).pipe(
    switchMap(f => f.controls.newPassword.valueChanges.pipe(startWith(f.controls.newPassword.value)))), { initialValue: '' });
  protected readonly rules = computed(() => RULES.map(r => ({ text: r.text, met: r.test(this.value()) })));
}
