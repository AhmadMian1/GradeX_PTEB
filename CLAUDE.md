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
- Revised Phase 2 (paper upload and scanning) is implemented: an examination starts from an uploaded question paper (`Features/PaperUploads`), read on the server by PdfPig + Tesseract (Windows x64, `GradeX.AI/tessdata`) and a rule-based reader behind `IPaperInterpreter`. Question papers are confidential: apart from the Claude evaluation below, never send them to an outside OCR or AI service without the user's decision. Values under 85% confidence must be confirmed by a person. Activation requires the nine checks in `Readiness.cs`. Files are stored encrypted under `Storage:Path`.
- Phase 3 (answer-book scanning, record verification, booklet assembly) is implemented in `Features/Scanning`. Phase 4 evaluates only books in `ReadyForEvaluation`.
- Phase 4 (AI evaluation and examiner marking) is implemented in `Features/Evaluation` and `GradeX.AI/Evaluation`. Claude evaluates the answers (user decision: identity hidden): only inside pages with their barcode covered, questions, key and rubric may be sent; never the cover, name, roll number, barcode or book code. The API key comes from user secrets or the environment (`Ai:ApiKey`), never from a repository file.
- Physical Examination Control approval (user decision, 2026-12-22) replaces examiner marking: after AI marking and the automated checks, an Exam Admin holding the Physical Control duty (or Super Admin) checks each question, may change a mark with a reason, then approves (marks final and locked) or rejects with a reason (back for correction or re-evaluation). Nobody approves a book they scanned, corrected, checked answers on or sent to the AI. Reviewers see book codes, never candidates. Moderation and publication (Phase 5) get their own tables; never change `MarkSheets` after submission.
- Phase 4 runs read → confirm mapping → mark (`AnswerReadings`, `ReadAnswers`). Only confirmed answers go to AI marking; the reader never gets the key or rubric. Auto-confirm threshold lives in `EvaluationSettings`, changed only with `Evaluations.Configure` (Super Admin by default). Optional questions (user decision, 2026-12-22): when more are answered than the paper asks for, the highest marks count (`PaperRules.Total`), e.g. all 10 answered with "attempt any 7" counts the 7 highest. Spec stages 4.2–4.8 (preprocessing records, workload, moderation, subject closure) are not built yet.
- Every inside page carries a barcode (user decision). `PageBarcodes` compares it with the cover; only a page number in the barcode allows naming a missing page.
- Covers and barcodes are read locally only (user decision): PDFtoImage, ZXing.Net and Tesseract behind `IAnswerBookReader` (`GradeX.AI/Scanning`), so a better handwriting engine can replace it later. Low-confidence values go to the operator; Claude evaluation above is the only approved outside use of scans.
- The barcode inventory is imported per examination (user decision): CSV/Excel or ranges, optional centre.
- Answer-book approval needs a second person with `AnswerBooks.Approve` (Exam Admin by default; user decision). Anyone who uploaded, re-read, typed a barcode, corrected the cover, settled a page or accepted an exception on a book can never approve it (`ApprovalRules.MakersAsync`). Scanning Operators accept warnings only; critical exceptions need `AnswerBooks.ResolveCritical`.
- Papers, answer keys and rubrics are approved by an Exam Admin with the papers duty, or Super Admin, never by their maker (rubric approval moved from the removed Head Examiner role, 2026-12-22).
- Papers, answer keys and rubrics are versioned and locked once submitted or approved; never edit approved content in place.
- Separate approval is mandatory (user decision): whoever created, edited or submitted a version can never approve or reject it, not even a Super Admin. Use `ApprovalWorkflow` and record every step in `DocumentEvents`.
- Roles (user decision, 2026-12-22): only Super Admin and Exam Admin are staff roles; Scanning Operator, Examiner and Head Examiner are removed. Student stays only for viewing published results (Phase 5). Super Admin manages users, configuration and final system approvals; Exam Admin has no account management. Super Admin ticks duties per Exam Admin (papers/keys/rubrics, scanning, answer-book approval, AI evaluation, Physical Control approval); a duty grants a fixed set of permissions.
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
