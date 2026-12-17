import { newPasswordForm } from './password-fields';

describe('newPasswordForm', () => {
  it.each([['Good#Pass12', true], ['Sh0rt#', false], ['nouppercase1#', false], ['NoDigitsHere#', false], ['NoSymbols1234', false]])(
    'policy: %s', (password, valid) => {
      const form = newPasswordForm();
      form.setValue({ newPassword: password, confirmPassword: password });
      expect(form.valid).toBe(valid);
    });

  it('re-checks the confirmation when the password changes', () => {
    const form = newPasswordForm();
    form.setValue({ newPassword: 'Good#Pass12', confirmPassword: 'Good#Pass12' });
    form.controls.newPassword.setValue('Other#Pass12');
    expect(form.controls.confirmPassword.hasError('mismatch')).toBe(true);
  });
});
