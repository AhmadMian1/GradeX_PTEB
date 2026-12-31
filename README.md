# GradeX

AI-assisted examination management and answer-sheet evaluation for the Punjab Board of Technical Education (PBTE), Lahore.

**Status: Phase 5 of 5, in progress.** Done: foundation and security; examination management from an uploaded question paper (details and questions read on this server, then checked by a person), registration by roll number or bulk import, answer keys (typed in, or read from an uploaded file of the official answers and checked by a person), marking rubrics, approval by a second person and activation; answer-book scanning in two steps (first pages, then answer pages joined to their book by barcode), with batches, barcode inventory, cover reading, checks against PBTE records, page inventory, exceptions, approval by a second person, hand-over to evaluation); AI evaluation with a reason for every mark, automated checks, Physical Examination Control approval of the marks, and an evaluation report per student. Phase 5 so far: approved subject marks, compilation of candidate results and validation (stages 5.1 to 5.3). Results are **provisional** (marks and percentage only) until the official PBTE result rules are configured; approval, publication and the student portal follow.

| Layer | Technology |
|---|---|
| Frontend | Angular 21, Angular Material, SCSS |
| Backend | ASP.NET Core 10 Web API, Clean Architecture, CQRS with MediatR 12 |
| Database | SQL Server, Entity Framework Core 10 |
| Sign-in | JWT, rotating refresh tokens, Google Authenticator (TOTP) |

## Run it locally

You need the .NET 10 SDK, Node.js 24, and SQL Server on `localhost` with Windows sign-in.

```powershell
# 1. Once: create local secrets. Prints the first Super Admin password.
powershell -ExecutionPolicy Bypass -File deployment\setup-dev.ps1

# 2. API on http://localhost:5080. Creates GradeX_DB and applies migrations.
dotnet run --project backend\GradeX.API

# 3. In a second terminal: the app on http://localhost:4200
cd frontend\gradex-angular
npm ci
npm start
```

Sign in as `superadmin` with the printed password, scan the QR code with Google Authenticator, save the recovery codes, then choose your own password. Run `setup-dev.ps1` again if you need to see the first password; it keeps existing values.

### Roles

GradeX has two staff roles. Only a Super Admin creates, edits, activates, deactivates and deletes accounts.

| Role | Does | Never |
|---|---|---|
| **Exam Admin** | The modules the Super Admin ticks for them (user decision, 2026-12-30). A new Exam Admin starts with **answer checking** and **front-page scanning** only. Can be given any of: upload and check question papers and answer keys, register candidates, write keys and rubrics, import barcodes, scan answer books, settle pages and exceptions (critical ones too), start AI evaluation, confirm answers, check the AI marks question by question (changing a mark needs a reason), and compile and validate provisional results | Approve anything; manage users, roles or permissions |
| **Super Admin** | Users, roles, settings, and **every approval**: papers, answer keys, rubrics, answer books, and final marks (approve or send back with a reason) | Approve work they did themselves |

The Super Admin chooses each Exam Admin's modules and operations on the user's page (**Users → open the user → Modules and operations**); the change applies at once. Approvals, accounts, roles and permissions can never be given to an Exam Admin (the database refuses them too). Exam Admins who existed before 30 December 2026 kept everything they had.

**Delete** removes an account that has never done any work in GradeX. An account with any work on record (an upload, a check, a save, an audit entry) can only be deactivated, so the record of who did what stays complete. A Super Admin account cannot be deleted, and nobody can delete their own.

Nobody approves their own work, not even a Super Admin: not a paper they wrote, not a book they scanned, and not marks on a book they scanned, corrected, checked answers on, sent to the AI, or gave or checked marks on. If a Super Admin changes a mark, another Super Admin must approve that book. The Student role is kept for published results (Phase 5).

- Swagger: <http://localhost:5080/swagger> (development only)
- Password-reset emails are written to `backend\GradeX.API\App_Data\mail` in development instead of being sent.
- Different SQL Server: `dotnet user-secrets set "ConnectionStrings:GradeX" "Server=...;Database=GradeX_DB;..." --project backend\GradeX.API`
- Uploaded question papers are stored encrypted in `backend\GradeX.API\App_Data\documents`. Set `Storage:Path` to keep them elsewhere, and back that folder up with the database.
- Question papers are read on this server with PdfPig and Tesseract OCR (Windows x64). They are read without any outside service. Try it with [documentation/samples](documentation/samples). The session, technology and subject code are typed by a person, not read; any of them that the official records do not have yet is added when you save the examination (a new subject asks for its passing marks).
- Answer books are read on this server too: page images with PDFtoImage, barcodes with ZXing.Net, covers with Tesseract. Values below 85% confidence go to a person. The barcode on every inside page is compared with the cover. Scans are stored encrypted beside the question papers. Try it with the sample first pages, answer pages and barcode list in [documentation/samples](documentation/samples).
- Scanning has two separate steps. **Step 1** scans the first page of each book: serial, barcode, roll number, name, date and subject are read from it. **Step 2** scans the answer pages, either into one book or as a pile of many books: each page joins the book whose serial its barcode carries, in page-number order. Pages whose barcode cannot be read wait under *Answer pages without a book* until a person places them or sets them aside with a reason.
- The official answer key is uploaded on its own, separately from the question paper (paper, **Answer key** tab, **Upload answer key file**). It is read on this server only, like the question paper. Each answer found is a suggestion; answers read with less than 85% confidence can only be used after a person ticks that they checked them against the file. The key is still approved by a second person.
- **Results** (sidebar): *Approved subject marks* lists, per examination, the marks a Super Admin approved, with progress per subject. *Result compilation* builds candidate results from those marks only, then runs seven checks (candidates, duplicates, registered subjects, subject marks, approvals still valid, marks within the maximum, totals). Anything wrong is listed as an exception. A batch can be recompiled (all candidates or one), validated again, exported as a CSV marked *Provisional*, or discarded with a reason. Only the written paper counts for now: a subject whose total is larger than its paper (practical or sessional marks) shows as incomplete.
- **Front page scanning** (sidebar, and *Operations* on the dashboard): upload a JPG, JPEG or PNG image of a student's answer-sheet front page. GradeX reads it on this server (ZXing for the barcode, Tesseract for the printed and written boxes): barcode, serial number, roll number in figures and words, examination, date, subject, subject code, technology, paper A or B, and whether the two signatures are there. The image is shown beside the values. Values read with less than 85% confidence are marked *Unclear* and must be ticked as checked; values not found stay empty and are never guessed. Fields are found from their printed labels, so front pages with and without a *Candidate's Name* row both work; the name is read only where that row exists. When the small digits under the barcode are misread, the serial is filled from the decoded barcode and marked *Unclear* for a person to check. **Confirm and save** stores the image (encrypted) and the values in SQL Server and locks them. A barcode or serial number can be saved only once; the same roll number and subject twice needs *Different examination* ticked. **Upload again** cancels the page and starts over. Checks: [documentation/front-page-verification.md](documentation/front-page-verification.md).
- **Answer checking** (sidebar, the Exam Admin's start page): one answer book is checked in three steps on a horizontal stepper, driven by the roll number. **1. Front Page (Scan Roll No.)**: the front page is read on this server as above; *Confirm and continue* saves and locks it and opens an answer book (`SUB-yyyy-nnnnn`) keyed by roll number and subject code. From then on a bar on top shows *Roll No: … | Subject: …*. **2. Question Paper (Reference Only)**: upload the subject's question paper (PDF, JPG or PNG); its questions and marks are read on this server, no form and no typing. Tick the questions read with less than 85% confidence and confirm; every later answer book of the same subject and examination reuses it, and *Replace the question paper* uploads a new one. **3. Answer Pages (Save & Check)**: upload the inside pages (several images or one PDF), no barcodes needed. They are saved in order as pages 2, 3, 4…; the thumbnail strip moves or removes a page. **Save & Send to AI Checking** sends only the inside pages (any barcode painted over) and the question text and marks to Claude, never the front page, roll number, name or barcode. There is no answer key in this flow, so Claude marks from the questions alone and every mark says so. An Exam Admin then checks each question (a changed mark needs a reason) and sends the marks for approval; a Super Admin who did not work on the book approves them (final and locked) or sends the book back. Checks: [documentation/checking-verification.md](documentation/checking-verification.md).
- The dashboard shows the three steps in order (question paper and answer key, scanning, AI evaluation and Physical Control) with the figures of each step the user takes part in.

### Turn on AI evaluation

The AI (Claude, by Anthropic) reads and marks the answers. It needs an API key from the [Claude Console](https://platform.claude.com), which Anthropic bills by use. Set it yourself, then restart the API:

```powershell
dotnet user-secrets set "Ai:ApiKey" "your key" --project backend\GradeX.API
```

Never put the key in a file of this repository. Without a key everything else works, and books wait under **AI evaluation** until the key is added.

- **Sent to Anthropic:** the written inside pages with their barcodes covered, the questions, the approved answer key and the rubric.
- **Never sent:** the first page, and with it the name, roll number and serial number. A page whose barcode cannot be covered is held back; the automated checks report it, and Physical Examination Control reads it. GradeX cannot remove a name a student writes inside an answer.
- The AI reads first, without the answer key. Answers it is unsure of (below 85%, set by a Super Admin under **AI evaluation → Settings**) wait for a person on **Answers as read**; only confirmed answers are marked.
- After marking, automated checks look for withheld pages, unreadable answers and accepted page problems. A book with problems waits under **Needs correction**: evaluate it again, or accept the problems with a reason. Then **Physical Control approval** checks every mark. Approved marks are final; a book that is sent back must be corrected and evaluated again.
- `Ai:AutoEvaluate` (default `true`) evaluates each book as soon as it is handed over. Set it to `false` to start books by hand.

## Test

```powershell
dotnet test GradeX.slnx                              # unit and API integration tests
cd frontend\gradex-angular; npm test -- --watch=false
```

Integration tests create and delete their own database on LocalDB. Set `GRADEX_TEST_SQL` to a connection string to use another server.

## Folders

| Path | Contents |
|---|---|
| `backend/GradeX.Domain` | Entities, permission and role definitions. No dependencies. |
| `backend/GradeX.Application` | Commands, queries, validation, security rules |
| `backend/GradeX.Infrastructure` | EF Core, migrations, tokens, encryption, email |
| `backend/GradeX.AI` | Reading question papers (file checks, page images, text and OCR, the rule-based reader of details and questions) and answer books (pages, barcode, cover); the AI evaluator |
| `backend/GradeX.API` | Controllers, authentication, middleware |
| `frontend/gradex-angular` | Angular app |
| `database/GradeX_DB.sql` | Migration script for production, safe to run repeatedly. With sqlcmd, pass `-I`. |
| `deployment` | Developer setup, publishing, configuration example |
| `documentation` | [Architecture](documentation/architecture.md), [API](documentation/api.md), checks for [Phase 1](documentation/phase-1-verification.md), [Phase 2](documentation/phase-2-verification.md), [Phase 3](documentation/phase-3-verification.md) and [Phase 4](documentation/phase-4-verification.md) |
| `tests` | Unit and integration tests |

Deployment is described in [deployment/README.md](deployment/README.md).
