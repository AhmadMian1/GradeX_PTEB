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
| PaperVersions | Total marks, instructions, status, who submitted and approved | Papers |
| PaperParts | Marks and how many questions to attempt | PaperVersions |
| Questions | Questions and subquestions | PaperParts, Questions (parent) |
| AnswerKeys, AnswerKeyItems | Versioned model answers, one item per question | PaperVersions, Questions |
| MarkingRubrics, RubricItems, RubricPoints | Versioned marking rules, one item per question | PaperVersions, Questions |
| DocumentEvents | Append-only approval history of one paper version, answer key or rubric; a trigger rejects changes | PaperVersions, AnswerKeys or MarkingRubrics; Users |
| ExaminerAssignments | Examiner, workload, date, status | Users, PaperVersions |
| AnswerBookAllocations | One candidate's answer book for one paper | RegistrationSubjects, Papers, ExaminerAssignments |

### Question paper uploads (Phase 2)

| Table | Purpose | Relationships |
|---|---|---|
| PaperUploads | One uploaded file: name, size, pages, SHA-256, storage key, status (Queued, Processing, NeedsReview, Failed, Verified, Discarded) | Papers (once verified) |
| PaperUploadFields | One row per detail of the form: current value, the value read, confidence, page and evidence, confirmed or not | PaperUploads |
| PaperFieldChanges | Append-only history of every value read, edited or confirmed; a trigger rejects changes | PaperUploads, Users |
| PaperExtractions | Each reading of the file: engine, timings, mean confidence, the recognized text | PaperUploads |

`PaperVersions` also records its original (`SourceUploadId`), duration, and who confirmed the questions against the original. `Questions` record the page, confidence and the reason a question needs checking.

Change the schema with:

```powershell
dotnet ef migrations add <Name> -p backend/GradeX.Infrastructure -s backend/GradeX.Infrastructure -o Persistence/Migrations
dotnet ef migrations script --idempotent -p backend/GradeX.Infrastructure -s backend/GradeX.Infrastructure -o database/GradeX_DB.sql
```

Run the script with `sqlcmd -I` (quoted identifiers on), or in SQL Server Management Studio.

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
| Activating an examination | Shown as Active. Nine conditions, listed on the Activation screen (`Features/Examinations/Readiness.cs`): complete examination information with dated papers; an uploaded original for every paper; verified details; an approved version; questions confirmed against the original; valid registrations; approved answer keys; approved rubrics; examiners whose workload covers the candidates. |
| Official registration data | Imported as Excel or CSV, up to 10,000 rows. A file with any error changes nothing, unless "import the correct rows" is chosen; every row's result is shown, and the wrong rows can be downloaded, corrected and imported again. Optional columns: centre and the subject codes the candidate is entered for. A registration must match the roll number, registration number, name, technology, centre and entered subjects. |
| Shared papers | Registering links a candidate to each subject's paper. The paper is never copied per candidate. |
| Marks | Copied to the examination, so later changes to a subject do not alter it. |
| Versions | Papers, keys and rubrics go Draft, Submitted, Approved, Superseded. Submitted and approved content is locked. The database allows one open (draft or submitted) and one approved version of each. |
| New paper version | Starts as a copy, with the approved key and rubric as drafts. Approving it moves open assignments to it. |
| Attempt rules | A part or question says how many to attempt; empty means all. Questions sharing a choice label count as one. Submitting checks that the marks add up. |
| Assignments | Made per paper. An answer book is unique per candidate subject and paper, so each subject can go to a different examiner and no book goes to two. |

## Separate approval

Papers, answer keys and rubrics follow the same steps. The rules are in `Features/Approvals/ApprovalWorkflow.cs`.

| Step | Who | Result |
|---|---|---|
| Submit | Manage permission | Checked for completeness, then locked |
| Withdraw | Manage permission | Draft again |
| Reject | Approve permission, not a maker; a reason is required | Draft again, with the reason shown |
| Approve | Approve permission, not a maker | Approved; the earlier approved version becomes Superseded |

- A **maker** is anyone who created, edited or submitted that version. There is no exception, not even for a Super Admin, so at least two people are needed.
- Starting a new version makes you its maker, including the key and rubric drafts copied with it.
- `DocumentEvents` records who did what and when, and names the fields that changed. It never contains question or answer text.
- The database also refuses a version whose approver is its submitter (`CK_*_SeparateApproval`).
- Each step is also written to the audit log, as are role assignments and changes to role permissions.

## Default roles

| Role | Does | Does not |
|---|---|---|
| Super Admin | Users, roles, system configuration; access to every module | Approve own work |
| Exam Admin | Examinations, candidates, papers, keys, rubrics, assignments; approves other people's work | Manage accounts or roles |
| Examiner | Evaluates assigned answer books and submits marks | Any administration |
| Head Examiner / Moderator | Approves marking rubrics written by others; moderates evaluations; may draft answer keys and rubrics | Approve papers or answer keys; manage accounts |

An account may hold several roles and then has the permissions of all of them. Exam Admin has no account management because whoever can reset passwords or assign roles could approve their own work through another account. A Super Admin can still grant those permissions to a role, except creating users.

## Reading question papers

1. **Upload** (`POST /api/paper-uploads`). The file is checked by its content, not its name: PDF up to 30 pages, or a JPG or PNG between 600 and 10,000 pixels a side, at most 20 MB. Encrypted or damaged PDFs and a file uploaded before are refused. The file is stored with AES-256-GCM (`EncryptedDocumentStorage`); reading it again is audited.
2. **Read** in the background (`ExtractionWorker`). Pages with real text are read with PdfPig; scanned pages are rendered at 300 dpi and read with Tesseract. The work is local: no page leaves the server.
3. **Interpret** (`GradeX.AI/Papers`). `HeadingReader` finds the examination, session, date, subject, code, technology, paper type, duration, marks and instructions, each with a confidence and the line it came from. `QuestionReader` finds parts, questions, subquestions, choices, marks and attempt rules. Both are rule-based and sit behind `IPaperInterpreter`, so a trained model can replace them later.
4. **Review.** A value below 85% confidence, or one that was not found, is flagged and must be corrected or ticked as checked. Values are matched against official records (session, technology, subject code and name, maximum marks) and an existing examination. Nothing is accepted silently.
5. **Verify** (needs Papers.Manage and Examinations.Manage) creates or extends the examination, adds the subject, and attaches the file to a draft paper version.
6. **Questions** are extracted into that draft. Flagged ones (formulas, figures, low certainty, numbering gaps, missing marks) must be marked as checked, and the whole structure confirmed against the original, before the version can be submitted. Any later edit asks for confirmation again.

The question paper carries no barcode that GradeX reads; answer-book barcodes arrive with scanning in Phase 3.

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
