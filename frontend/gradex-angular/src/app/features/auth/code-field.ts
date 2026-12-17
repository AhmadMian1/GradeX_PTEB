import { Component, input } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';

export const codeControl = () => new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/^\d{6}$/)] });

@Component({
  selector: 'gx-code-field',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInput],
  template: `
    <mat-form-field>
      <mat-label>6-digit code</mat-label>
      <input matInput [formControl]="control()" inputmode="numeric" autocomplete="one-time-code" maxlength="6">
      <mat-error>Enter the 6 digits shown in the app.</mat-error>
    </mat-form-field>
  `,
  styles: `input { font-size: 20px; letter-spacing: .25em; font-variant-numeric: tabular-nums; }`,
})
export class CodeField {
  readonly control = input.required<FormControl<string>>();
}
