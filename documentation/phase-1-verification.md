# Phase 1: how to verify

Start both servers as described in the [README](../README.md), then check:

| # | Do this | Expect |
|---|---|---|
| 1 | Sign in with a wrong password | One message that does not reveal whether the user exists |
| 2 | Sign in as `superadmin` | QR code, then recovery codes, then a forced password change |
| 3 | Reload the page | Still signed in |
| 4 | Users: create an Exam Admin | Temporary password shown once |
| 5 | Sign in as the Exam Admin in a private window | Only Dashboard, Examinations, Academic setup, AI evaluation and My account in the menu |
| 6 | Deactivate the Exam Admin while signed in | Signed out on their next action |
| 7 | Users → the Exam Admin → **Set duties**, tick *Scanning* | The scanning menu appears on their next action. Roles cannot be created: GradeX has two staff roles |
| 8 | Audit log: open an entry | Who, when, from where, and old and new values |
| 9 | Fail a sign-in 5 times | Account locked for 15 minutes; Unlock appears on the user page |
| 10 | Sign out, then use a recovery code | Works once |

Automated coverage: password and TOTP rules, lockout including parallel guesses, code and refresh-token replay, session limits, permissions per endpoint, privilege escalation, concurrent edits, audit immutability, and the Angular interceptors and guards.
