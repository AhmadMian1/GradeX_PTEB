# Architecture

## Layers

`API → Infrastructure → Application → Domain`, with `AI → Application`. The Domain references nothing. Interfaces live in Application; Infrastructure and AI implement them.

A request goes: controller → MediatR → validation → handler → EF Core. Handlers use `IApplicationDbContext` directly; a repository layer over EF Core would only repeat it.

## Database

Business tables inherit `AuditableEntity`: `Id`, `IsActive`, `CreatedAt/By`, `UpdatedAt/By`, `RowVersion`. The DbContext fills the audit fields. `CreatedBy` and `UpdatedBy` are user ids without a foreign key, because that would make `Users` reference itself on every row. All times are UTC. Records are deactivated, not deleted.

| Table | Purpose | Relationships |
|---|---|---|
| Users | Accounts, lockout and MFA state | |
| Roles | 6 system roles; custom roles start at id 1000 | |
| Permissions | Defined in code, seeded by migration | |
| UserRoles | Role assignments | Users, Roles |
| RolePermissions | Permissions of a role | Roles, Permissions |
| UserSessions | One row per signed-in device | Users |
| RefreshTokens | Hashes of issued refresh tokens | UserSessions |
| PasswordResetTokens | Hashes of emailed reset tokens | Users |
| MfaRecoveryCodes | Hashes of recovery codes | Users |
| AuditLogs | Append-only history; a trigger rejects changes | Users (actor, target) |

### Examination tables (Phase 2)

| Table | Purpose | Relationships |
|---|---|---|
| AcademicSessions | For example 2026-2027 | |
| Technologies | Technologies and trades | |
| Subjects | Code, maximum and passing marks | |
| TechnologySubjects | Which technologies teach a subject | Technologies, Subjects |
| Examinations | Code, dates, status, registration open or closed | AcademicSessions |
| ExaminationSubjects | Subjects examined per technology, with a copy of the marks | Examinations, Technologies, Subjects |
| Candidates | Registration number, name, father's name | Technologies |
| OfficialRollNumbers | Imported official registration list | Examinations, Technologies |
| ExamRegistrations | One candidate in one examination, with the roll number | Examinations, Candidates |
| RegistrationSubjects | Subjects a candidate sits | ExamRegistrations, ExaminationSubjects |
| Papers | Type, date, time and duration. The dates form the date sheet. | Examinations, Subjects |
| PaperVersions | Total marks, instructions, approval | Papers |
| PaperParts | Marks and how many questions to attempt | PaperVersions |
| Questions | Questions and subquestions | PaperParts, Questions (parent) |
| AnswerKeys, AnswerKeyItems | Versioned model answers, one item per question | PaperVersions, Questions |
| MarkingRubrics, RubricItems, RubricPoints | Versioned marking rules, one item per question | PaperVersions, Questions |
| ExaminerAssignments | Examiner, workload, date, status | Users, PaperVersions |
| AnswerBookAllocations | One candidate's answer book for one paper | RegistrationSubjects, Papers, ExaminerAssignments |

Change the schema with:

```powershell
dotnet ef migrations add <Name> -p backend/GradeX.Infrastructure -s backend/GradeX.Infrastructure -o Persistence/Migrations
dotnet ef migrations script --idempotent -p backend/GradeX.Infrastructure -s backend/GradeX.Infrastructure -o database/GradeX_DB.sql
```

## Security decisions

| Topic | Decision |
|---|---|
| MFA | Required for every account. The password step returns only a short-lived challenge, never access. |
| Tokens | 10-minute access token in browser memory; refresh token in an HttpOnly, Secure, SameSite=Strict cookie. |
| Session limits | 30 minutes idle, 10 hours in total. |
| Refresh reuse | Each token works once. Replaying an old one after 30 seconds ends the session. |
| Revocation | The session and permissions are read from the database on every request, so changes apply at once. |
| Passwords | PBKDF2-SHA512, 210,000 iterations. At least 10 characters with upper, lower, digit and symbol. |
| Lockout | 5 failed passwords or codes lock the account for 15 minutes. |
| Authenticator secrets | Encrypted with AES-256-GCM. Codes cannot be replayed. |
| Escalation | Nobody can manage an account or grant a role with administrative permissions they lack. |
| Creating users | Super Admin only. `Permissions.SuperAdminOnly` lists permissions no other role can be granted; a check constraint enforces it. |
| Last Super Admin | Cannot be deactivated or lose the role. |
| Audit | Written in the same transaction as the change. Contains no passwords, codes or tokens. |

The audit trigger stops the application and ordinary SQL users. A database administrator can still disable it, so limit that access.

## Examination rules

| Topic | Decision |
|---|---|
| Examination status | Draft, Scheduled, In progress, Completed. Draft, scheduled and running examinations can be cancelled. Registration can be open only while Scheduled. |
| Starting an examination | Every subject needs a paper, and every paper a date and an approved version. |
| Official registration data | Imported as CSV. A file with any error changes nothing. A registration must match the roll number, registration number, name and technology. |
| Marks | Copied to the examination, so later changes to a subject do not alter it. |
| Versions | Papers, keys and rubrics go Draft, Approved, Superseded. Approved content is locked. The database allows one draft and one approved version of each. |
| New paper version | Starts as a copy, with the approved key and rubric as drafts. Approving it moves open assignments to it. |
| Attempt rules | A part or question says how many to attempt; empty means all. Questions sharing a choice label count as one. Approval checks that the marks add up. |
| Assignments | Made per paper. An answer book is unique per candidate subject and paper, so each subject can go to a different examiner and no book goes to two. |

## For Phases 3 and 4

- **Scanning:** `GET /api/registrations/lookup` confirms a roll number and returns the candidate's subjects. The barcode is never part of this data.
- **Evaluation:** `GET /api/papers/{id}/evaluation-package` is the only source of marking data. It fails until the paper, answer key and rubric are all approved.
- **Marking:** `AnswerBookAllocations` says which examiner marks which answer book. Assignment status is set by hand until marking exists.

## Adding a permission

1. Append it to `Permissions.All` with a new id, and to `SystemRoles.DefaultPermissions`.
2. Add a migration and regenerate the SQL script.
3. Protect the endpoint with `[HasPermission(...)]`.
4. Mirror the code in `src/app/core/auth/permissions.ts`, then use `permissionGuard`, `*gxCan` and the sidebar's `needs`.

## Dashboard figures

A figure is `null`, and its card is hidden, when the user lacks the permission to view that data. "Assigned examiners" counts examiners with open assignments.
