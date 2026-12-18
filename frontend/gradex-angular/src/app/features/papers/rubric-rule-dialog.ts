import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Observable, finalize } from 'rxjs';
import { MarkingRow } from '../../core/api/academic.models';
import { showErrorsOn } from '../../core/http/api-error';

const lines = (text: string) => text.split('\n').map(line => line.trim()).filter(Boolean);

/** Marking points with a running total, plus the other rules of one question. */
@Component({
  selector: 'gx-rubric-rule-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInput, MatSelectModule, MatButtonModule, MatIcon, MatCheckbox],
  template: `
    <h2 mat-dialog-title>Marking rules for question {{ question.number }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="gx-form">
        @if (error(); as message) { <p class="gx-alert error" role="alert">{{ message }}</p> }
        <p class="gx-muted">{{ question.text }}</p>
        <div class="head"><h3>Marking criteria</h3><span role="status" [class.bad]="total() !== question.maximumMarks">{{ total() }} of {{ question.maximumMarks }} marks</span></div>
        <div formArrayName="points">
          @for (point of form.controls.points.controls; track point; let i = $index) {
            <fieldset class="criterion" [formGroupName]="i">
              <legend class="gx-small gx-muted">Criterion {{ i + 1 }}</legend>
              <div class="point">
                <mat-form-field class="grow"><mat-label>What earns the marks</mat-label><input matInput formControlName="description" maxlength="1000" autocomplete="off"><mat-error>Describe what earns the marks.</mat-error></mat-form-field>
                <mat-form-field class="marks"><mat-label>Marks</mat-label><input matInput type="number" step="any" min="0.25" formControlName="marks"><mat-error>Above 0.</mat-error></mat-form-field>
                <button mat-icon-button type="button" [attr.aria-label]="'Remove criterion ' + (i + 1)" [disabled]="form.controls.points.length === 1" (click)="form.controls.points.removeAt(i)"><mat-icon>close</mat-icon></button>
              </div>
              <mat-form-field><mat-label>Evidence the examiner looks for (optional)</mat-label><input matInput formControlName="evidence" maxlength="1000" autocomplete="off"><mat-hint>For example: states the formula and substitutes the values.</mat-hint></mat-form-field>
              <mat-checkbox formControlName="allowsPartial">Part of these marks may be given</mat-checkbox>
            </fieldset>
          }
        </div>
        <div><button mat-stroked-button type="button" (click)="add()"><mat-icon>add</mat-icon>Add criterion</button></div>
        <mat-form-field class="first"><mat-label>Partial marking rules (optional)</mat-label><textarea matInput formControlName="partialMarkingRules" rows="2" maxlength="4000"></textarea></mat-form-field>
        <mat-form-field><mat-label>When the answer gets zero marks (optional)</mat-label><textarea matInput formControlName="zeroMarkConditions" rows="2" maxlength="2000"></textarea><mat-hint>For example: the wrong law is stated, or only the final answer is given.</mat-hint></mat-form-field>
        @if (question.answerType === 'numerical') {
          <div class="point">
            <mat-form-field class="grow"><mat-label>Numerical tolerance</mat-label><input matInput type="number" step="any" min="0" formControlName="numericalTolerance"><mat-hint>0 accepts only the exact answer.</mat-hint><mat-error>Enter 0 or more.</mat-error></mat-form-field>
            <mat-form-field class="type"><mat-label>Measured as</mat-label><mat-select formControlName="toleranceType"><mat-option value="absolute">Plus or minus</mat-option><mat-option value="percent">Percent</mat-option></mat-select></mat-form-field>
          </div>
        }
        <mat-form-field><mat-label>Accepted alternative methods (optional)</mat-label><textarea matInput formControlName="alternativeMethods" rows="2" placeholder="One per line"></textarea><mat-hint>One per line.</mat-hint></mat-form-field>
        <mat-form-field><mat-label>Common mistakes (optional)</mat-label><textarea matInput formControlName="commonMistakes" rows="2" placeholder="One per line"></textarea><mat-hint>One per line.</mat-hint></mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end"><button mat-button mat-dialog-close type="button">Cancel</button><button mat-flat-button type="submit" [disabled]="busy()">Save rules</button></mat-dialog-actions>
    </form>
  `,
  styles: `
    h3 { font-size: 15px; font-weight: 600; margin: 0; }
    .head { display: flex; justify-content: space-between; font-variant-numeric: tabular-nums; margin-bottom: 6px; } .bad { color: var(--gx-amber-text); font-weight: 600; }
    .point { display: flex; gap: 10px; align-items: flex-start; } .grow { flex: 1; } .marks { width: 110px; flex: none; } .type { width: 170px; flex: none; }
    .first { margin-top: 14px; }
    .criterion { border: 1px solid var(--gx-line); border-radius: 8px; padding: 6px 12px 10px; margin: 0 0 12px; display: grid; gap: 6px; }
  `,
})
export class RubricRuleDialog {
  private readonly data = inject<{ row: MarkingRow; save: (body: Record<string, unknown>) => Observable<unknown> }>(MAT_DIALOG_DATA);
  private readonly dialog = inject(MatDialogRef);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly question = this.data.row.question;
  private readonly rule = this.data.row.rule;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = this.fb.group({
    points: this.fb.array((this.rule?.points ?? [{ description: '', marks: this.question.maximumMarks, evidence: null, allowsPartial: false }]).map(p => this.point(p.description, p.marks, p.evidence ?? '', p.allowsPartial))),
    partialMarkingRules: [this.rule?.partialMarkingRules ?? ''],
    zeroMarkConditions: [this.rule?.zeroMarkConditions ?? ''],
    numericalTolerance: [this.rule?.numericalTolerance ?? (null as number | null), this.question.answerType === 'numerical' ? [Validators.required, Validators.min(0)] : []],
    toleranceType: [this.rule?.toleranceType ?? 'absolute'],
    alternativeMethods: [(this.rule?.alternativeMethods ?? []).join('\n')],
    commonMistakes: [(this.rule?.commonMistakes ?? []).join('\n')],
  });
  private readonly points = toSignal(this.form.controls.points.valueChanges, { initialValue: this.form.controls.points.value });
  protected readonly total = computed(() => Math.round(this.points().reduce((sum, p) => sum + (Number(p.marks) || 0), 0) * 100) / 100);

  private point(description = '', marks: number | null = null, evidence = '', allowsPartial = false) {
    return this.fb.group({
      description: [description, [Validators.required, Validators.pattern(/\S/)]], marks: [marks, [Validators.required, Validators.min(0.01)]], evidence: [evidence], allowsPartial: [allowsPartial],
    });
  }
  protected add(): void {
    const left = this.question.maximumMarks - this.total();
    this.form.controls.points.push(this.point('', left > 0 ? left : null));
  }

  protected save(): void {
    if (this.form.invalid) return this.form.markAllAsTouched();
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.data.save({
      points: v.points.map(p => ({ ...p, evidence: p.evidence.trim() || null })), partialMarkingRules: v.partialMarkingRules || null, zeroMarkConditions: v.zeroMarkConditions.trim() || null, numericalTolerance: v.numericalTolerance, toleranceType: v.toleranceType,
      alternativeMethods: lines(v.alternativeMethods), commonMistakes: lines(v.commonMistakes),
    }).pipe(finalize(() => this.busy.set(false))).subscribe({ next: () => this.dialog.close(true), error: (e: unknown) => this.error.set(showErrorsOn(this.form, e)) });
  }
}
