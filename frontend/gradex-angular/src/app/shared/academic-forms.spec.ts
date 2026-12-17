import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { nextNumber } from '../features/papers/paper-structure';
import { Field, FormDialog, FormDialogOptions, toApiValue } from './form-dialog';
import { examTime } from './record-status';

const field = (type: Field['type']): Field => ({ key: 'x', label: 'X', type });

describe('toApiValue', () => {
  it('converts inputs to what the API expects', () => {
    expect(toApiValue(field('text'), '  Civil ')).toBe('Civil');
    expect(toApiValue(field('text'), '   ')).toBeNull();
    expect(toApiValue(field('number'), '2.5')).toBe(2.5);
    expect(toApiValue(field('number'), '')).toBeNull();
    expect(toApiValue(field('time'), '09:30')).toBe('09:30:00');
    expect(toApiValue(field('lines'), 'a\n\n b \n')).toEqual(['a', 'b']);
    expect(toApiValue(field('toggle'), false)).toBe(false);
  });
});

describe('examTime', () => {
  it('shows start and end', () => {
    expect(examTime({ examDate: '2027-05-03', startTime: '09:00:00', durationMinutes: 180 })).toBe('9:00 AM to 12:00 PM');
    expect(examTime({ examDate: null, startTime: null, durationMinutes: 180 })).toBe('');
  });
});

describe('nextNumber', () => {
  it('continues numbers and letters', () => {
    expect(nextNumber([], false)).toBe('1');
    expect(nextNumber([], true)).toBe('a');
    expect(nextNumber([{ number: '9' }], false)).toBe('10');
    expect(nextNumber([{ number: 'b' }], true)).toBe('c');
    expect(nextNumber([{ number: 'ii' }], true)).toBe('');
  });
});

describe('FormDialog', () => {
  function setup(save: FormDialogOptions['save']) {
    const close = vi.fn();
    const data: FormDialogOptions = { title: 'T', submit: 'Save it', fields: [{ key: 'name', label: 'Name', required: true }], save };
    TestBed.configureTestingModule({ providers: [{ provide: MAT_DIALOG_DATA, useValue: data }, { provide: MatDialogRef, useValue: { close } }] });
    const fixture = TestBed.createComponent(FormDialog);
    fixture.detectChanges();
    const type = (value: string) => { const i = fixture.nativeElement.querySelector('input'); i.value = value; i.dispatchEvent(new Event('input')); };
    const submit = async () => { fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit')); await fixture.whenStable(); fixture.detectChanges(); };
    return { close, type, submit, text: () => fixture.nativeElement.textContent as string };
  }

  it('does not save until required fields are filled, then closes with the result', async () => {
    const save = vi.fn(() => of({ id: 7 }));
    const { close, type, submit } = setup(save);
    await submit();
    expect(save).not.toHaveBeenCalled();
    type('Civil');
    await submit();
    expect(save).toHaveBeenCalledWith({ name: 'Civil' });
    expect(close).toHaveBeenCalledWith({ id: 7 });
  });

  it('stays open and shows what the server objected to', async () => {
    const { close, type, submit, text } = setup(() => throwError(() => new HttpErrorResponse({ status: 409, error: { title: 'Already exists.' } })));
    type('Civil');
    await submit();
    expect(close).not.toHaveBeenCalled();
    expect(text()).toContain('Already exists.');
  });
});
