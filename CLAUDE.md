# GradeX: PBTE AI-Powered Examination Evaluation System

Standing brief for all development in this repository. The product name is **GradeX** (the folder is spelled `GardeX`); use `GradeX` in code, namespaces and UI.

## Role and objective

Act as Senior Solution Architect, Senior Angular Developer, Senior ASP.NET Core Developer, SQL Server Database Architect and AI Integration Engineer.

Build, from scratch, a secure, modern, AI-assisted examination management and answer-sheet evaluation system for the Punjab Board of Technical Education (PBTE), Lahore, Pakistan. It digitizes physical answer books, verifies candidate and examination information, recognizes handwritten answers, assists examiners in evaluating answers, manages moderation, and compiles final results.

Development is divided into **5 phases**. The user sends the prompt for each phase; do not start a phase or invent its scope before then.

## Technology stack (all five phases)

| Layer | Technology |
|---|---|
| Frontend | Angular + TypeScript + SCSS |
| UI | Angular Material or NG-ZORRO (choose one, then use it throughout) |
| Backend | ASP.NET Core Web API (C#) |
| Architecture | Clean Architecture + CQRS/MediatR |
| Database | Microsoft SQL Server |
| ORM | Entity Framework Core |
| AI | OCR + handwriting recognition + NLP/AI (question mapping, evaluation) |
| Authentication | JWT + Google Authenticator TOTP MFA |
| API documentation | Swagger / OpenAPI |
| Version control | Git |

## Development rules

- Always inspect and reuse the existing project structure, entities and services before adding new code.
- Build module by module, phase by phase. Never generate the complete application in one response.
- Keep architecture, coding standards, naming conventions and database relationships consistent.
- Do not break existing modules when developing new ones.
- Angular: create reusable components, services, guards, interceptors and shared UI elements.
- Backend: implement validation, DTOs, commands, queries, handlers, API endpoints, and repositories where appropriate.
- Database: use proper constraints, indexes, foreign keys, transactions and migrations.
- Enforce role-based authorization on both frontend and backend.
- Every screen must have functional buttons, forms, filters, search, pagination, validation and API integration where applicable.
- No fake static data in the final implementation. Seed data is allowed for development and testing only.
- Include error handling, logging, loading states, empty states and success notifications.
- Add unit and integration tests for important business rules.
- Provide complete code files at their correct folder paths.
- Update README.md and technical documentation after every phase.

## PBTE business rules (must never be violated)

1. A barcode identifies only the physical answer-book or answer-sheet serial number. It contains no candidate or examination information.
2. Candidate information is linked through the candidate's roll number and official registration.
3. One candidate can have multiple subjects, with a different examiner for each subject.
4. One examination paper can contain multiple parts, questions and subquestions.
5. Students may answer questions in a different order from the paper.
6. An answer may continue across multiple scanned pages.
7. Blank pages are recorded as blank, not missing.
8. The system must not claim to identify the exact missing physical page if the booklet has no internal page numbers or markers.
9. AI-generated marks are recommendations only. The authorized examiner has final academic authority.
10. AI recommendations, examiner marks, moderation decisions and published results are stored separately.
11. Uncertain OCR, barcode, page or answer-mapping results are sent for manual verification.

## UI design direction

Modern, professional institutional dashboard design.

| Token | Value |
|---|---|
| Midnight Emerald (sidebar, primary buttons) | `#0E3B2E` |
| Emerald accent | `#14805E` |
| Tangerine (accent) | `#F28500` |
| Amber | `#D97706` |
| Background | `#F6F9F7` |
| White | `#FFFFFF` |

Use a consistent sidebar, top navigation, breadcrumbs, dashboard KPI cards, professional tables, status indicators, filters, dialogs and responsive layouts.

## Required output for every module

1. Module overview and business workflow
2. Database tables and relationships
3. Backend implementation with complete file paths
4. API endpoints and request/response examples
5. Angular screens and reusable components
6. Frontend services and API integration
7. Validation, authorization and error handling
8. Unit and integration tests
9. README/documentation updates
10. Step-by-step instructions to run and verify the module

## Gate between modules

Do not move to the next module until the current one builds successfully, its database migrations work, its APIs are tested, and its UI is connected to the backend.

## Project decisions

- Phase 1 (foundation and security) is implemented. Read `documentation/architecture.md` before adding modules.
- Phase 2 (examinations, candidates, papers, answer keys, rubrics, assignments) is implemented. Phases 3 and 4 must read marking data only through `GetEvaluationPackageQuery` and roll numbers through `FindRegistrationQuery`.
- Revised Phase 2 (paper upload and scanning) is implemented: an examination starts from an uploaded question paper (`Features/PaperUploads`), read on the server by PdfPig + Tesseract (Windows x64, `GradeX.AI/tessdata`) and a rule-based reader behind `IPaperInterpreter`. Question papers are confidential: apart from the Claude evaluation below, never send them to an outside OCR or AI service without the user's decision. Values under 85% confidence must be confirmed by a person. Activation requires the nine checks in `Readiness.cs`. Files are stored encrypted under `Storage:Path`. Session, technology and subject code are typed by a person, never read from the paper (user decision, 2026-12-30); values the records lack are added on **Save examination** (a new subject needs passing marks typed by a person, never guessed).
- Phase 3 (answer-book scanning, record verification, booklet assembly) is implemented in `Features/Scanning`. Phase 4 evaluates only books in `ReadyForEvaluation`.
- Phase 4 (AI evaluation and examiner marking) is implemented in `Features/Evaluation` and `GradeX.AI/Evaluation`. Claude evaluates the answers (user decision: identity hidden): only inside pages with their barcode covered, questions, key and rubric may be sent; never the cover, name, roll number, barcode or book code. The API key comes from user secrets or the environment (`Ai:ApiKey`), never from a repository file.
- Physical Examination Control approval (user decision, 2026-12-22) replaces examiner marking: after AI marking and the automated checks, an Exam Admin checks each question and may change a mark with a reason; a Super Admin then approves (marks final and locked) or rejects with a reason (back for correction or re-evaluation) (`Evaluations.Approve`, user decision 2026-12-26). Nobody approves a book they scanned, corrected, checked answers on, sent to the AI, or gave or checked marks on (`MarkingRules.ApprovalBlockerAsync`). Reviewers see book codes, never candidates. Moderation and publication (Phase 5) get their own tables; never change `MarkSheets` after submission.
- Phase 4 runs read → confirm mapping → mark (`AnswerReadings`, `ReadAnswers`). Only confirmed answers go to AI marking; the reader never gets the key or rubric. Auto-confirm threshold lives in `EvaluationSettings`, changed only with `Evaluations.Configure` (Super Admin by default). Optional questions (user decision, 2026-12-22): when more are answered than the paper asks for, the highest marks count (`PaperRules.Total`), e.g. all 10 answered with "attempt any 7" counts the 7 highest. Spec stages 4.2–4.8 (preprocessing records, workload, moderation, subject closure) are not built yet.
- Phase 5 stages 5.1–5.3 (approved subject marks, compilation, validation) are implemented in `Features/Results` (`ResultCompiler`). Results read only approved `MarkSheets` and never change them. Results stay provisional (marks and percentage only): the user will send the official PBTE result rules and result-card format, and stage 5.4 (pass, fail, grades, card) is built only from that document; never invent rules, pass marks, weightings, seals or signatures. Only the written paper counts for now (user decision); a subject worth more than its paper is incomplete. Result approval and publication will be Super Admin only and never by the compiler. Student sign-in (user decision): roll number + registration number + a visible check code, with limited, logged tries; students see only their own published results. The Phase 5 spec's palette is not used: keep the emerald theme.
- Phase 6 (integration, testing, pilot, deployment) follows `documentation/integration-audit.md`. User decisions, 2026-12-27: no moderation (Super Admin approval of marks is final; spec stage 4.6 and workflow step 20 dropped); no blind marking, so the pilot compares AI marks with final checked marks and must say that this is not an independent accuracy measure; stages 6.1–6.8 go ahead while Phase 5 completion waits for the PBTE rules.
- Every inside page carries a barcode (user decision). `PageBarcodes` compares it with the cover; only a page number in the barcode allows naming a missing page.
- Covers and barcodes are read locally only (user decision): PDFtoImage, ZXing.Net and Tesseract behind `IAnswerBookReader` (`GradeX.AI/Scanning`), so a better handwriting engine can replace it later. Low-confidence values go to the operator; Claude evaluation above is the only approved outside use of scans.
- The barcode inventory is imported per examination (user decision): CSV/Excel or ranges, optional centre.
- Scanning has two separate steps (user decision, 2026-12-23; never one combined option in the UI): step 1 first pages (each page starts a book, which waits as `AwaitingAnswerPages`), step 2 answer pages into one book or as a pile sorted by page barcode (`Features/Scanning/ScanSteps.cs`). Unmatched pages need a person, with a reason. The old `POST batches/{id}/files` stays API-only.
- The official answer key is uploaded separately from the question paper (user decision, 2026-12-23) and read locally only (`AnswerKeyInterpreter`, `Features/Marking/AnswerKeyFiles.cs`). Answers are suggestions; under 85% a person must tick them as checked; the uploader is a maker of the key version.
- The dashboard shows the three workflow steps ("Start here", `DashboardDto.Workflow`), with figures only for steps the user may view.
- Answer-book approval needs a second person with `AnswerBooks.Approve` (Super Admin only since 2026-12-26). Anyone who uploaded, re-read, typed a barcode, corrected the cover, settled a page or accepted an exception on a book can never approve it (`ApprovalRules.MakersAsync`). Exam Admins settle warnings and critical exceptions.
- Papers, answer keys and rubrics are approved by a Super Admin, never by their maker.
- Papers, answer keys and rubrics are versioned and locked once submitted or approved; never edit approved content in place.
- Separate approval is mandatory (user decision): whoever created, edited or submitted a version can never approve or reject it, not even a Super Admin. Use `ApprovalWorkflow` and record every step in `DocumentEvents`.
- Roles (user decision, 2026-12-22): only Super Admin and Exam Admin are staff roles; Scanning Operator, Examiner and Head Examiner are removed. Student stays only for viewing published results (Phase 5). Two-user model (user decision, 2026-12-26, replaces duties): every Exam Admin automatically does all examination work and checking; the Super Admin gives every approval (paper, key, rubric, answer book, final marks, and rejections), enforced by `Permissions.SuperAdminOnly` and `CK_RolePermissions_SuperAdminOnly`. Exam Admin cannot manage users, roles or permissions. Never reintroduce duties.
- Per-Exam-Admin permissions (user decision, 2026-12-30, replaces "no per-user ticks"): the Super Admin ticks each Exam Admin's modules and operations (`UserPermissions`; only permissions of the Exam Admin role, never `SuperAdminOnly`, enforced by `CK_UserPermissions_NeverSuperAdminOnly`). New Exam Admins start with answer checking and front-page scanning (`SystemRoles.NewExamAdminPermissions`); existing ones kept all. Later modules are kept, off for new Exam Admins.
- Deleting users (user decision, 2026-12-30): Super Admin only (`Users.Delete`); only an account with no work on record (`IUserActivity`) is deleted (soft: `DeletedAt`, username and email freed); otherwise deactivate. Never delete a Super Admin or yourself.
- Front-page scanning (user decision, 2026-12-30) is a standalone module (`Features/FrontPages`), not tied to an examination or batch: JPG/PNG read locally by `IAnswerBookReader`, reviewed, then saved and locked. PBTE prints front pages with and without a "Candidate's Name" row: fields are found from their printed labels (`CoverLabels`), with `CoverTemplate` as fallback; an answer-book page with a header of labelled lines (Roll No, Candidate's Name, Technology / Trade, Subject, Date, Paper) is read after its labels (`CoverLabels.IsHeader`), and details it lacks stay empty for a person; on an unknown layout nothing counts as reliably read; the name is read only where the row exists and is never sent to answer-book scanning (`AnswerBookReading.CandidateName`). A decoded barcode is trusted; a misread printed serial is filled from it as Unclear. Barcode and serial are unique among saved pages; same roll number and subject needs "Different examination". The three-step answer checking flow below builds on it.
- Three-step answer checking (user decision, 2026-12-30) is the Exam Admin's main screen (`Features/Checking`, `api/workflow`, `/checking/new`): 1. front page (confirm saves it and opens a `StudentAnswerSubmission` keyed by roll number and subject code), 2. the subject's question paper as reference only (read locally, no form, no typed questions; reused for the same subject and examination, replaceable), 3. inside pages without barcodes, in order from page 2. Only inside pages (barcodes painted over, and a printed header with Roll No and Subject painted white across the page, `PageHeaders`; a page whose header is not found stays local) and question text and marks go to Claude. No answer key here: Claude marks from the questions only (`MarkingRequest.WithoutKey`) and every AI mark says so. An Exam Admin checks each mark (`Checking.Mark`, reason when changed); a Super Admin who did not work on the book approves (`Evaluations.Approve`, `CheckingRules.ApprovalBlockerAsync`). New Exam Admins start with answer checking and front pages.
- Simple Angular forms use `FormDialogs` (`shared/form-dialog.ts`). Load their options when the dialog opens, not from a page signal that may still be empty.
- Visual Studio locks the Debug build while it runs the API; build and test with `-c Release`.
- Only Super Admin can create users (user decision). Enforced by `Permissions.SuperAdminOnly` and a database check constraint; never grant `Users.Create` to another role.
- Examiner assignments and book allocation (Phase 2) are no longer used for marking after the two-role decision (2026-12-22); while the module remains, only Super Admin manages it (`Permissions.SuperAdminOnly`).
- Theme: Midnight Emerald `#0E3B2E`, white and Tangerine `#F28500` (user decision). Tangerine is an accent only: never small text on white, and emerald text on tangerine buttons. Use the `--gx-*` variables in `src/styles.scss`, not raw hex. PBTE emblem: `public/pbte-logo.png`, always on a white tile. Sign-in pages have two columns: emerald brand panel and white form (`auth-layout.ts`, `src/auth-theme.scss`). Accounts come only from a Super Admin, so never add sign-up or social sign-in there.
- UI library: Angular Material. Angular stays on 21 until Node is 24.15 or later.
- MediatR stays on 12.x (last Apache-2.0 line).
- Forms without `[formGroup]` must use `(submit)` with `preventDefault()`; `(ngSubmit)` silently reloads the page there.
- `dotnet run` needs the secrets created by `deployment/setup-dev.ps1`.

## Product overview (from the user)

GradeX modernizes PBTE's examination and result-processing workflow:

1. **Digitize:** scan physical answer books; verify barcode serial numbers, candidate roll numbers, examination details and page inventory.
2. **Recognize and recommend:** OCR and handwriting recognition identify answers, map them to the correct questions, and recommend marks from approved answer keys and marking rubrics.
3. **Evaluate and moderate:** dedicated portals for administrators, scanning operators, examiners and head examiners to manage examinations, verify answer books, review AI recommendations, mark, and moderate.
4. **Publish:** compile results subject by subject and give students secure access to their published results.

Goals: efficiency, accuracy, transparency and accountability. Final marking and result approval always stay under authorized human control.
