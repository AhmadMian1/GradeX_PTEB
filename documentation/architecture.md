# Architecture

## Layers

`API → Infrastructure → Application → Domain`, with `AI → Application`. The Domain references nothing. Interfaces live in Application; Infrastructure and AI implement them.

A request goes: controller → MediatR → validation → handler → EF Core. Handlers use `IApplicationDbContext` directly; a repository layer over EF Core would only repeat it.

## Database

Business tables inherit `AuditableEntity`: `Id`, `IsActive`, `CreatedAt/By`, `UpdatedAt/By`, `RowVersion`. The DbContext fills the audit fields. `CreatedBy` and `UpdatedBy` are user ids without a foreign key, because that would make `Users` reference itself on every row. All times are UTC. Records are deactivated, not deleted.

| Table | Purpose | Relationships |
|---|---|---|
| Users | Accounts, lockout and MFA state | |
| Roles | Super Admin (1), Exam Admin (2), Student (6). Ids 3–5 (Scanning Operator, Examiner, Head Examiner) were removed and are never reused; no other role can be created | |
| Permissions | Defined in code, seeded by migration | |
| UserRoles | Role assignments | Users, Roles |
| UserDuties | Duties of an Exam Admin (papers, scanning, book approval, AI evaluation, Physical Control), who gave them and when. Removed with the Exam Admin role | Users |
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
| ExaminerAssignments, AnswerBookAllocations | No longer used since the two-role decision (2026-12-22); the tables keep their history | Users, PaperVersions, RegistrationSubjects |

### Question paper uploads (Phase 2)

| Table | Purpose | Relationships |
|---|---|---|
| PaperUploads | One uploaded file: name, size, pages, SHA-256, storage key, status (Queued, Processing, NeedsReview, Failed, Verified, Discarded) | Papers (once verified) |
| PaperUploadFields | One row per detail of the form: current value, the value read, confidence, page and evidence, confirmed or not | PaperUploads |
| PaperFieldChanges | Append-only history of every value read, edited or confirmed; a trigger rejects changes | PaperUploads, Users |
| PaperExtractions | Each reading of the file: engine, timings, mean confidence, the recognized text | PaperUploads |

`PaperVersions` also records its original (`SourceUploadId`), duration, and who confirmed the questions against the original. `Questions` record the page, confidence and the reason a question needs checking.

### Evaluation (Phase 4)

| Table | Purpose | Relationships |
|---|---|---|
| AnswerReadings | One AI reading of a book: status, attempts, retry time, model, pages sent and withheld, who sent it for marking. Only one active per book (filtered unique index) | AnswerBooks, PaperVersions |
| ReadAnswers | One piece of writing as read: pages, transcript, confidence of the reading and of the question, the question the AI suggested, the question a person confirmed, status (needsReview, confirmed, unreadable, notAnAnswer), correction. What the AI read can never change (trigger `TR_ReadAnswers_KeepOriginal`) | AnswerReadings, Questions |
| ReadAnswerChanges | Every decision on a read answer: question and status before and after, text before and after, reason, who and when. Append-only (trigger) | ReadAnswers |
| EvaluationSettings | One row: the confidence below which a person checks the AI's reading (default 85%) and whether sure answers are confirmed by themselves. Changed by Super Admin only | |
| EvaluationRuns | One AI marking of a book: status, attempts, retry time, model, pages sent and withheld, unmatched writing, token use, error, what the automated checks found (`CheckProblems`, `ChecksPassed`) and who accepted the problems with which reason | AnswerBooks, AnswerReadings, PaperVersions, AnswerKeys, MarkingRubrics |
| MarkRecommendations | Per question: transcript, pages, recommended marks, marks and reason per rubric point, feedback, confidences. Append-only (trigger) | EvaluationRuns, Questions |
| MarkSheets | One Physical Examination Control check of one book: reviewer, status (in progress, submitted = approved, rejected), total, comment (the reason when rejected). Locked once approved or rejected (trigger). One open sheet per book (filtered unique index); rejected sheets stay as history | AnswerBooks, Users, MarkingRubrics |
| ExaminerMarks | The final mark per question, with reason and feedback, and whether it counts. Locked once the sheet is approved or rejected (trigger) | MarkSheets, Questions, MarkRecommendations |

`AnswerBookPages` also keeps the barcode read on each page, whether it matches the cover, and the page number in it.

### Answer-book scanning (Phase 3)

| Table | Purpose | Relationships |
|---|---|---|
| ScanningBatches | Number (`BTH-2026-00001`), paper, optional technology and centre, scan date, operator, status (Draft, Open, Closed) | Examinations, Papers, Technologies, Users |
| ScannedFiles | One uploaded file: name, type, size, pages, SHA-256, encrypted storage key, status | ScanningBatches, AnswerBooks |
| AnswerBooks | One digital booklet (`AB-2026-000001`): status, barcode serial, roll number, candidate, subject registration, paper version, page counts, approval | ScanningBatches, Papers, BarcodeInventory, ExamRegistrations, Candidates, RegistrationSubjects, PaperVersions |
| BarcodeInventory | Serial numbers issued for an examination, optional centre, Issued or Voided with a reason | Examinations |
| AnswerBookBarcodes | Every barcode read or typed: value, source, confidence, image, validation, reason, person. Append-only (trigger) | AnswerBooks |
| CoverExtractions | Each reading of the cover: engine, page, mean confidence | AnswerBooks |
| CoverFields | Current value of each cover field, the value read, confidence, image of where it was read, who confirmed it | AnswerBooks |
| CoverFieldCorrections | Every value read, corrected or confirmed, with the old value and the reason. Append-only (trigger) | AnswerBooks, Users |
| BookletVerificationRecords | Each run of the six record checks and its outcome | AnswerBooks |
| AnswerBookPages | Every page received: sequence, source file and page, image, measures, classification | AnswerBooks, ScannedFiles |
| PageClassifications | Every classification of a page by the system or a person, with the reason. Append-only (trigger) | AnswerBookPages, Users |
| PageAnomalies | Possible duplicates, damage, unreadable or rotated pages, uncertain content or order, missing sheets | AnswerBooks, AnswerBookPages |
| BookletExceptions | Problems needing a person: type, severity (Warning or Critical), expected and found values, resolution | AnswerBooks, Users |
| BookletApprovalRecords | Approvals, rejections and returns, with the checklist at that moment. Append-only (trigger) | AnswerBooks, Users |
| ProcessingJobs | Background reading of a book: queued, running, completed or failed, with attempts and the error | AnswerBooks, Users |

Constraints worth knowing:

- A barcode serial and a subject registration each belong to at most one answer book that is not rejected (filtered unique indexes).
- `CK_AnswerBooks_Pages`: written + blank + not yet accounted for = pages received.
- `CK_AnswerBooks_Approved`: an approved book has an approver, an inventory barcode, a subject registration and a paper version.
- `CK_AnswerBooks_SeparateApproval`: the approver is not the person who created the book.
- A correction by a person needs a reason (`CK_CoverFieldCorrections_Reason`); a rejection or return needs a comment.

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
| Creating users, giving duties | Creating users: Super Admin only. `Permissions.SuperAdminOnly` lists permissions no other role can be granted; a check constraint enforces it. Duties are set with `Users.AssignRoles` (Super Admin by default), never on your own account. |
| Last Super Admin | Cannot be deactivated or lose the role. |
| Audit | Written in the same transaction as the change. Contains no passwords, codes or tokens. |

The audit trigger stops the application and ordinary SQL users. A database administrator can still disable it, so limit that access.

## Examination rules

| Topic | Decision |
|---|---|
| Examination status | Draft, Scheduled, In progress, Completed. Draft, scheduled and running examinations can be cancelled. Registration can be open only while Scheduled. |
| Activating an examination | Shown as Active. Nine conditions, listed on the Activation screen (`Features/Examinations/Readiness.cs`): complete examination information with dated papers; an uploaded original for every paper; verified details; an approved version; questions confirmed against the original; valid registrations; approved answer keys; approved rubrics; at least one active Exam Admin with the Physical Control duty (check `control`). |
| Official registration data | Imported as Excel or CSV, up to 10,000 rows. A file with any error changes nothing, unless "import the correct rows" is chosen; every row's result is shown, and the wrong rows can be downloaded, corrected and imported again. Optional columns: centre and the subject codes the candidate is entered for. A registration must match the roll number, registration number, name, technology, centre and entered subjects. |
| Shared papers | Registering links a candidate to each subject's paper. The paper is never copied per candidate. |
| Marks | Copied to the examination, so later changes to a subject do not alter it. |
| Versions | Papers, keys and rubrics go Draft, Submitted, Approved, Superseded. Submitted and approved content is locked. The database allows one open (draft or submitted) and one approved version of each. |
| New paper version | Starts as a copy, with the approved key and rubric as drafts. |
| Attempt rules | A part or question says how many to attempt; empty means all. Questions sharing a choice label count as one. Submitting checks that the marks add up. |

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

## Roles and duties

Two staff roles (user decision, 2026-12-22). Physical Examination Control is an approval stage given as a duty, not a role.

| Role | Does | Does not |
|---|---|---|
| Super Admin | Users, roles, duties, system configuration, final system approvals; every module, including Physical Control | Approve own work |
| Exam Admin | Sees the dashboard, examinations, academic setup and evaluations; the rest comes from duties | Manage accounts, roles or duties |
| Student | Kept for published results (Phase 5) | Any staff work |

A duty grants a fixed set of permissions (`Domain/Identity/Duties.cs`). Effective permissions are the role permissions plus the duty permissions, the latter only while the user holds an active Exam Admin role (`PermissionQueries.EffectivePermissionsAsync`, read on every request).

| Duty | Permissions |
|---|---|
| Papers, keys and rubrics | View and manage examinations, candidates, papers, keys, rubrics, barcode inventory; approve papers, keys and rubrics made by others |
| Scanning | View and manage scanning; accept warnings |
| Answer-book approval | View scanning and candidates; resolve warnings and critical exceptions; approve answer books |
| AI evaluation | `Evaluations.Run`: start evaluation, confirm answers, accept automated-check problems |
| Physical Control approval | `Evaluations.Mark`: check, change, approve or reject marks |

Physical Control holders see book codes only: the base Exam Admin role has no Candidates.View, so a reviewer stays blind unless also given the papers or approval duty. Anyone who uploaded, read again, typed a barcode, corrected the cover, settled a page or accepted an exception on a book cannot approve it, not even a Super Admin.

The migration `TwoRolesAndPhysicalControl` gave existing Exam Admins the papers, book approval and AI evaluation duties, Scanning Operators the scanning duty, and Examiners the Physical Control duty; all three removed roles became Exam Admin. Head Examiners received no duty.

Exam Admin has no account management because whoever can reset passwords or assign roles could approve their own work through another account.

## Reading question papers

1. **Upload** (`POST /api/paper-uploads`). The file is checked by its content, not its name: PDF up to 30 pages, or a JPG or PNG between 600 and 10,000 pixels a side, at most 20 MB. Encrypted or damaged PDFs and a file uploaded before are refused. The file is stored with AES-256-GCM (`EncryptedDocumentStorage`); reading it again is audited.
2. **Read** in the background (`ExtractionWorker`). Pages with real text are read with PdfPig; scanned pages are rendered at 300 dpi and read with Tesseract. The work is local: no page leaves the server.
3. **Interpret** (`GradeX.AI/Papers`). `HeadingReader` finds the examination, session, date, subject, code, technology, paper type, duration, marks and instructions, each with a confidence and the line it came from. `QuestionReader` finds parts, questions, subquestions, choices, marks and attempt rules. Both are rule-based and sit behind `IPaperInterpreter`, so a trained model can replace them later.
4. **Review.** A value below 85% confidence, or one that was not found, is flagged and must be corrected or ticked as checked. Values are matched against official records (session, technology, subject code and name, maximum marks) and an existing examination. Nothing is accepted silently.
5. **Verify** (needs Papers.Manage and Examinations.Manage) creates or extends the examination, adds the subject, and attaches the file to a draft paper version.
6. **Questions** are extracted into that draft. Flagged ones (formulas, figures, low certainty, numbering gaps, missing marks) must be marked as checked, and the whole structure confirmed against the original, before the version can be submitted. Any later edit asks for confirmation again.

The question paper carries no barcode that GradeX reads.

## Scanning answer books

1. **Barcode inventory.** The checker imports the serial numbers printed on the books issued for an examination (CSV or Excel, or a range). A barcode identifies only the physical book; it never carries candidate or examination data.
2. **Batch.** An operator creates a batch for one paper of an **active** examination, opens it, and uploads PDF, JPG or PNG scans (`POST /api/scanning/batches/{id}/files`). Files are checked by content and SHA-256, stored encrypted and unchanged, and queued.
3. **Read** in the background (`AnswerBookWorker`). Each page is rendered, measured and classified as written, blank or uncertain. The barcode is decoded with ZXing and compared with the printed digits. The cover is read with Tesseract into twelve fields: roll number in figures and in words, examination, date, subject, code, technology, paper, two signatures and the marks table. Everything runs on this server behind `IAnswerBookReader` (`GradeX.AI/Scanning`), so a better handwriting engine can replace it later. Nothing is sent to an outside service.
4. **Check** (`BookletVerifier`). Six checks: barcode integrity (issued for this examination, not voided, on no other book), candidate (found by **roll number** in the official registration, registered, not cancelled, no other book for this subject), examination and date, subject and code, paper and its approved version, and cover data quality. A value below 85% confidence, missing or not matching becomes an exception: uncertain results always go to a person.
5. **Page inventory.** Pages are counted as received, written, blank, flagged (duplicate, damaged, unreadable) and not yet accounted for. Blank pages are recorded as blank, not missing. Unless the page barcodes carry page numbers the system never names a missing page; a person may record that sheets are missing, which blocks approval.
6. **Exceptions.** Warnings can be accepted with a reason by *Resolve exceptions*. Critical ones (barcode, candidate, registration, technology, date, subject code, paper, missing sheets, or an examination or subject far from the record) need *Resolve critical exceptions*. Correcting the cause closes an exception at the next check.
7. **Approval.** Twelve conditions (`ApprovalRules.ChecklistAsync` in `Features/Scanning/Approval.cs`). A second person with *Approve answer books* approves, rejects (for example a second scan of the same book, never evaluated) or returns it with a note.
8. **Hand-over.** An approved book becomes *Ready for evaluation* once its paper has an approved answer key and rubric (`GetEvaluationPackageQuery`); until then it waits as *Approved*.

| Status | Means |
|---|---|
| Uploaded, Processing | Received; being read |
| Barcode, cover, candidate or page verification pending | A person must check that part |
| Exception, Manual review | A critical exception is open, or the reading was unsure |
| Verified | Every check passed; waiting for a second person |
| Approved, Ready for evaluation | Approved; handed to evaluation once the marking data is approved |
| Rejected | Never evaluated; its barcode and subject registration are free again |

## AI evaluation and Physical Examination Control

1. **Start.** Handing a book over queues an `AnswerReading` (when the service has a key and `Ai:AutoEvaluate` is on). `EvaluationWorker` runs it in the background; an administrator can also start waiting or failed books.
2. **Prepare.** `AnonymousPageRenderer` renders each written inside page and paints over its barcode. The cover, anything that looks like a cover, and a page whose barcode cannot be covered are withheld and listed on the report. `EvaluationRequest` has no field for a name, roll number, serial number or book code.
3. **Read.** `ClaudeAnswerEvaluator.ReadAsync` (behind `IAnswerEvaluator`) asks for a transcript of each answer and the question it belongs to. The request carries the questions only, never the answer key or rubric, so the key cannot influence the reading. Answers may be in any order and run over several pages. Unsure words come back as `[?word?]`, unreadable ones as `[unclear]`. Each piece is stored as a `ReadAnswer`.
4. **Confirm the mapping.** `ReadingRules.Build` confirms a piece by itself only when settings allow it, it names a question no other piece claims, and both confidences reach the threshold in `EvaluationSettings`. Everything else waits on **Answers as read** (`/evaluations/{id}/answers`), where a person with `Evaluations.Run` compares it with the page and confirms the question, corrects the text, or marks it unreadable or not an answer. Each decision is kept in `ReadAnswerChanges`. **Send for AI marking** then queues the run; if nothing needed checking, it is queued by itself.
5. **Mark.** `MarkAsync` sends only confirmed answers, joined per question across pages, with only their pages, the model answer and rubric. It marks for understanding rather than keywords, with a reason for every rubric point and feedback for the student. Answers checked by a person are not flagged again for reading or mapping doubts.
6. **Check.** `RecommendationRules` holds every mark within its rubric point and flags answers with confidence under 85%, missing points or a note from the AI. The result is stored as `MarkRecommendation`; a trigger forbids changing it.
7. **Automated checks.** `EvaluationChecks.FindAsync` runs before the run completes: pages withheld from the AI, answers marked unreadable, and accepted page exceptions from scanning (incomplete booklet, page order, duplicate, damaged, unreadable or uncertain page). With problems the book stands at **Needs correction**: evaluate it again after correcting the cause, or someone with `Evaluations.Run` accepts the problems with a reason (`POST /api/evaluations/{id}/accept-checks`).
8. **Physical Examination Control** (`/marking`, `Evaluations.Mark`). A reviewer sees the pages, the question, the official answer, the rubric, the recommendation, the problems found and any earlier rejection, and accepts or changes each mark; a different mark needs a reason. Then the reviewer **approves** (every question needs a mark; the sheet becomes Submitted, final and locked by triggers) or **rejects** with a reason (the sheet becomes Rejected and locked; the book stands at **Returned** until it is evaluated again). Nobody decides on a book they scanned, corrected, checked answers on, sent to the AI or accepted checks on (`MarkingRules.MakersAsync`). AI recommendations stay separate in `MarkRecommendations`.
9. **Report.** `GET /api/evaluations/{id}/report` joins identity, pages, questions, recommendations, problems, the last rejection and the approved marks. The result stays provisional until Phase 5.

| Topic | Decision |
|---|---|
| More questions answered than asked for | All are marked and the highest marks count, as PBTE requires: with "attempt any 7" and all 10 answered, the 7 highest count. A compulsory question always counts (`PaperRules.Total`) |
| Blind review | Physical Control sees the book code only, without Candidates.View. The cover is shown only as its writing lines |
| Answer key or rubric replaced | Recommendations made from the old one are hidden until the book is evaluated again |
| Evaluating again | Allowed until Physical Control has saved a mark, and never after approval. Earlier runs and rejected sheets are kept |
| Pass or fail | Shown only when the paper carries all the marks of the subject |
| A request the AI declines | Retried on another Claude model by the service (`fallbacks`); the report names the model that answered |
| AI service busy or unreachable | `ServiceBusyException`: the reading or run goes back in the queue and is tried again after 2, 4 minutes; after 3 attempts it fails and an administrator can start it again |
| Stages | `EvaluationStages.Of`: not evaluated, reading, answers to check, AI marking, failed, needs correction, awaiting approval, under review, returned, approved |
| No AI result | A failed evaluation must be run again; marks are never given from the pages without an AI recommendation |
| Threshold | `Evaluations.Configure` (permission 41, Super Admin by default) sets it between 50% and 99% |

### Page barcodes

`PageBarcodes` compares the barcode on every inside page with the serial number of the cover. A page of another booklet is a critical exception; an unreadable one is a warning. When the barcode also carries a page number (`123456789-03`), missing, repeated and misordered pages are named. With the serial number alone, a missing page is never named. Booklets without page barcodes are handled as before.

## For Phase 5

- **Approved marks:** `MarkSheets` with `Status = Submitted` (approved by Physical Examination Control), their total and `ExaminerMarks`. Ignore `Rejected` sheets. Moderation decisions and published results belong in their own tables; never change a mark sheet.
- **Recommendations** stay in `MarkRecommendations` and are never results.

## Adding a permission

1. Append it to `Permissions.All` with a new id, and to `SystemRoles.DefaultPermissions`.
2. Add a migration and regenerate the SQL script.
3. Protect the endpoint with `[HasPermission(...)]`.
4. Mirror the code in `src/app/core/auth/permissions.ts`, then use `permissionGuard`, `*gxCan` and the sidebar's `needs`.

## Dashboard figures

A figure is `null`, and its card is hidden, when the user lacks the permission to view that data. "Approved answer books" counts books whose marks Physical Examination Control has approved.
