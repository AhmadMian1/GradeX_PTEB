# GradeX integration audit and gap analysis (Phase 6, step 1)

Date: 27 December 2026. Covers the code as it stands now. No code was changed to write this report.

## 1. Summary

GradeX is **not yet ready for a PBTE pilot**. Phases 1 to 4 work end to end in tests, and Phase 5 is only partly built. The main gaps:

1. **Phase 5 is unfinished.** Stages 5.1 to 5.3 are built: approved marks, compilation and validation. Stages 5.4 to 5.9 are not: result rules, approval and locking, publication, the student portal, the result card and reports. Stage 5.4 needs the official PBTE result rules.
2. **AI accuracy has never been measured.** No AI evaluation has run on a real PBTE answer book, because no AI key is set. Cover OCR was tried on one real book only.
3. **No pilot tooling.** There is no AI validation dashboard and no way to compare AI marks with independent human marks.
4. **No production operations.** There is no CI pipeline, no staging or production configuration, no backup or restore script (and no tested restore), no load test, and no monitoring page for failed jobs.
5. **Missing user documentation.** There are no user manuals, training material or UAT scripts.

Nothing found needs rebuilding. The gaps are missing pieces, not broken ones.

## 2. Status by phase

| Phase | Built | Not built | Tests |
|---|---|---|---|
| 1 Foundation and security | Sign-in with password and Google Authenticator, rotating refresh tokens, lockout (5 tries, 15 minutes), rate limits, users, roles, audit log (append-only in the database), dashboard | Nothing for the brief | Integration: Authentication 11, Administration 17. Unit: Security 13 |
| 2 Examinations, papers, keys, rubrics | Paper upload and local OCR, checking by a person under 85%, versioned papers, keys and rubrics, approval by someone other than the maker, nine readiness checks, registration by roll number and bulk import, answer-key file upload | Examiner assignment remains, but has not been used for marking since 22 Dec 2026 (decision) | Academic 15, PaperWorkflow 2, AnswerKeyFile 1 |
| 3 Scanning and booklet assembly | Two-step scanning, barcode inventory, local barcode and cover reading, checks against PBTE records, page barcodes, page inventory, exceptions, approval by a Super Admin | Only one real book tested | Scanning 5 (integration); 17 + 7 (unit) |
| 4 AI evaluation and control | Answer reading and mapping, confirmation by a person, AI marking with reasons, automated checks, Physical Examination Control (Exam Admin checks, Super Admin approves) | Moderation (spec stage 4.6), workload (4.4), preprocessing records (4.2), subject closure (4.8) | Evaluation 5; unit 16 |
| 5 Results | 5.1 to 5.3: approved marks, compilation, seven checks, provisional CSV | 5.4 to 5.9: rules, approval and lock, publication, student portal, result card, reports | Result 1; unit 3 |

Totals at the last run: 128 backend unit tests, 57 integration tests, 73 frontend tests, all passing.

## 3. Where the Phase 6 brief differs from earlier decisions

These earlier decisions stay in force unless you change them:

| Brief says | Decision in force | Effect on Phase 6 |
|---|---|---|
| Roles: Scanning Operator, Examiner, Head Examiner / Moderator | Two staff roles only (22 and 26 Dec 2026): Exam Admin does all the work, Super Admin gives every approval | UAT scripts and manuals are written for Super Admin, Exam Admin and Student |
| Step 8: examiners assigned to subjects | Assignments are not used for marking | Step 8 is left out of the end-to-end test |
| Step 19: examiner approves or adjusts AI marks | An Exam Admin checks each question and a Super Admin approves | Tested as Physical Examination Control |
| Step 20: Head Examiner moderation | No moderation (user decision, 27 Dec 2026): the Super Admin's approval of the marks is final | Step 20 is left out |
| Steps 22 and 23: result approval, lock and publication | Not built yet; approval will be by a Super Admin, never the compiler | Phase 5 has to be finished first |

## 4. The 24-step workflow today

| # | Step | Status |
|---|---|---|
| 1 | Admin signs in with password and MFA | Works, tested |
| 2 | Examination session created | Works, tested |
| 3–5 | Question paper uploaded, read by OCR, checked and approved | Works, tested with sample papers. Not measured on real PBTE papers |
| 6 | Candidates and roll numbers registered | Works, tested |
| 7 | Answer keys and rubrics approved | Works, tested |
| 8 | Examiners assigned | Not used (decision) |
| 9–10 | Scanning batch, answer books uploaded | Works, tested |
| 11–13 | Barcode and cover read, checked against inventory and records | Works; tested on samples and one real book. Accuracy not measured |
| 14 | Written and blank pages, booklet assembled | Works on samples. Accuracy not measured |
| 15 | Ready books go to AI evaluation | Works, tested |
| 16–18 | AI reads, maps and marks the answers | Works in tests with a stand-in AI. **Never run against the real AI on PBTE scripts** |
| 19 | Human checks and adjusts the marks | Works, tested (Physical Examination Control) |
| 20 | Moderation | Not used (decision, 27 Dec 2026) |
| 21 | Approved marks go to results | Works, tested |
| 22 | Result validated and approved | Validation works; **approval not built** |
| 23 | Result locked and published | **Not built** |
| 24 | Student sees the result | **Not built** |

## 5. Gaps by area

### 5.1 Functional testing
- **Has:** integration tests for every phase, run against a real SQL Server with the real API. Permission tests use real accounts of each role.
- **Missing:**
  - one test that runs the whole chain from paper to compiled result in a single scenario (today it is spread over several tests);
  - written test cases (positive, negative, boundary, permission) as a document for QA;
  - Phase 5 publication and student tests, which can't exist until those stages are built.

### 5.2 AI accuracy and pilot
- **Has:** confidence values are already stored, so most pilot figures can be computed without new data:
  - barcode and cover confidence, and cover corrections;
  - how sure the reading and the question match were (`ReadAnswers`), and every human correction (`ReadAnswerChanges`);
  - AI marks (`MarkRecommendations`) beside the final marks (`ExaminerMarks`);
  - exceptions.
- **Has:** the threshold under which a person must check the reading can already be changed by a Super Admin (`EvaluationSettings`).
- **Missing:**
  - the AI validation dashboard;
  - thresholds for cover and barcode reading, which are fixed at 85% in code;
  - pilot records that a person verified, for barcode, cover fields and blank pages (needed to measure accuracy, not just confidence);
  - the comparison of AI marks with final marks, shown as a report.
- **Limit (user decision, 27 Dec 2026, no blind marking):** the pilot compares the AI's marks with the final checked marks. The checker sees the AI's mark first, so the agreement figure shows how often people kept the AI's mark. It is not an independent measure of accuracy, and the dashboard says so.
- **Needs PBTE:** representative answer books and the agreement level PBTE will accept.

### 5.3 Security
- **Has:**
  - JWT with short-lived access tokens and refresh tokens that rotate;
  - TOTP MFA, lockout, rate limits;
  - permission checks on every endpoint, mirrored in the UI;
  - "Super Admin only" permissions enforced by a database check constraint;
  - nobody can approve their own work (papers, keys, rubrics, books, marks);
  - EF Core parameterised queries, FluentValidation, upload size limits, encrypted file storage, HSTS and HTTPS outside development;
  - an append-only audit log and locked mark tables (database triggers).
- **Missing:**
  - a written security test pass: OWASP checklist, a scan of the dependencies, and checks for tampered tokens, expired sessions, file-type spoofing and walking through record ids;
  - maker-checker for results, which is not built yet;
  - the student portal's protection against guessing roll numbers, not built yet.

### 5.4 Performance
- **Has:**
  - every list is paged on the server, with indexes on the main lookups;
  - background workers for paper reading, key reading, scanning and AI evaluation, which retry (3 attempts) and pick up interrupted jobs after a restart;
  - uploads are stored before processing, so a failed job loses no file.
- **Missing:**
  - load tests (several operators uploading at once, large PDFs, a big compilation, many students at publication);
  - measured response times and memory use.
- **Risk:** the workers run inside the API process, one job at a time per queue. That is fine for a pilot. For a full examination they may have to be moved to a separate worker service.

### 5.5 Database and data integrity
- **Has:** primary and foreign keys, unique and check constraints, 11 protective triggers, versioned papers, keys and rubrics, migrations, and an idempotent script (`database/GradeX_DB.sql`).
- **Missing:**
  - result versioning and locking (Phase 5);
  - a written backup strategy, backup and restore scripts, and a restore test.

### 5.6 Logging and monitoring
- **Has:** Serilog to console and daily files, `/health` (with a database check), audit entries for sign-ins, failures, lockouts and every approval, and a dashboard with workflow figures.
- **Missing:**
  - an administrator monitoring page: health, queue lengths, failed jobs across scanning, OCR and AI, and unresolved exceptions in one place;
  - alerts.

### 5.7 Deployment
- **Has:** `deployment/publish.ps1` (API and Angular on one address), `environment.example`, IIS instructions, secrets only in user secrets or environment variables, and the API refuses to start without valid keys.
- **Missing:**
  - settings for QA, staging and production;
  - CI (build and tests on every push);
  - instructions for HTTPS certificates;
  - a release checklist and a rollback procedure;
  - a backup schedule.

### 5.8 UAT, training and documentation
- **Has:** README, architecture, API reference, and a verification checklist for each phase (1 to 5).
- **Missing:**
  - UAT scripts per role;
  - user manuals for Super Admin, Exam Admin and Student;
  - training notes (scanning, exceptions, Physical Control, results);
  - deployment, backup, testing and pilot reports;
  - known limitations.

## 6. Needs PBTE confirmation or pilot evidence

1. Official result rules: pass marks, grades, divisions, supplementary rules, and the result-card format with its seals and signatures (stage 5.4).
2. Whether practical and sessional marks will come into GradeX, and from where.
4. The accuracy PBTE requires before AI marks are trusted as recommendations: for example, the share of questions within one mark of the examiner.
5. Confidence thresholds, to be set from the pilot results.
6. Production hosting: the servers, the SQL Server edition, backup storage and the certificate.
7. Data protection approval for sending inside pages (barcode covered, no identity) to the AI service during the pilot.

## 7. Proposed order of work

Each stage is built, tested and documented before the next one starts.

| Stage | Work | Needs from you |
|---|---|---|
| 6.0 | Commit and push the work done since the last commit | Done |
| 6.1 | Integration fixes and one end-to-end test from paper to compiled result; written functional test cases | Nothing |
| 6.2 | Monitoring page: health, queues, failed jobs, unresolved exceptions; retry from the page | Nothing |
| 6.3 | Security test pass and fixes; dependency scan | Nothing |
| 6.4 | AI validation dashboard from the stored data, configurable cover and barcode thresholds, and pilot verification records | Nothing to build; real books to measure |
| 6.6 | Database backup and restore scripts, a restore test, migration and rollback guide | Nothing |
| 6.7 | Environments (QA, staging, production), CI pipeline, deployment guide with HTTPS | Hosting details for production |
| 6.8 | Load tests and fixes for what they find | Nothing |
| 6.9 | Finish Phase 5: 5.4 to 5.9 | The official PBTE rules |
| 6.10 | UAT scripts, user manuals, training notes, final documentation and pilot report | Pilot results for the report |

Stages 6.1 to 6.4 and 6.6 to 6.8 start now (user decision, 27 Dec 2026). Stage 6.9 waits for the PBTE rules; 6.10 needs the pilot results.

## 8. Not claimed

- The AI's accuracy on PBTE scripts is unknown until the pilot measures it.
- Without page numbers in the page barcodes, GradeX does not name a missing page (business rule 8).
- Every AI mark is a recommendation; final marks are given by Exam Admin checking and Super Admin approval.

## 9. Decisions (27 December 2026)

1. The current work is committed and pushed first.
2. No moderation: the Super Admin's approval of the marks is final.
3. No blind marking: the pilot compares AI marks with the final checked marks, and the report states that limit.
4. Stages 6.1 to 6.8 go ahead now; Phase 5 completion (6.9) waits for the official rules.
