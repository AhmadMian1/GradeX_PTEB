import { auditLabel } from './audit-activity';
import { dayStart } from '../features/audit/audit-log-list';

describe('auditLabel', () => {
  it.each([
    ['Auth.LoginFailed', 'Login failed'], ['User.Created', 'User created'],
    ['User.MfaReset', 'User MFA reset'], ['Role.PermissionsChanged', 'Role permissions changed'],
  ])('%s', (action, label) => expect(auditLabel(action)).toBe(label));
});

describe('dayStart', () => {
  it('returns local midnight, and the following midnight for an inclusive end date', () => {
    expect(dayStart('2026-12-31')).toBe(new Date(2026, 11, 31).toISOString());
    expect(dayStart('2026-12-31', 1)).toBe(new Date(2027, 0, 1).toISOString());
    expect(dayStart(undefined)).toBeNull();
  });
});
