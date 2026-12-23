# GradeX

AI-assisted examination management and answer-sheet evaluation for the Punjab Board of Technical Education (PBTE), Lahore.

**Status: Phase 4 of 5.** Done: foundation and security; examination management from an uploaded question paper (details and questions read on this server, then checked by a person), registration by roll number or bulk import, answer keys, marking rubrics, approval by a second person and activation; answer-book scanning (batches, barcode inventory, cover reading, checks against PBTE records, page inventory, exceptions, approval by a second person, hand-over to evaluation); AI evaluation with a reason for every mark, automated checks, Physical Examination Control approval of the marks, and an evaluation report per student. Moderation and published results arrive in Phase 5.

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

### Roles and duties

GradeX has two staff roles. Only a Super Admin creates accounts.

- **Super Admin:** users, roles, duties, settings and final system approvals. Can also approve marks.
- **Exam Admin:** sees the dashboard, examinations and evaluations. Everything else comes from the **duties** a Super Admin ticks on the user's page (**Users → user → Set duties**):

| Duty | What it allows |
|---|---|
| Papers, keys and rubrics | Upload and check question papers, register candidates, write and approve papers, answer keys and rubrics, import barcodes |
| Scanning | Scan answer books, correct covers, settle pages, accept warnings |
| Answer-book approval | Approve scanned answer books, resolve critical exceptions |
| AI evaluation | Start AI evaluation, confirm answers, accept automated-check problems with a reason |
| Physical Control approval | Check the AI marks per question, change a mark with a reason, approve (final, locked) or send back with a reason |

Nobody approves their own work, whatever their duties: not a paper they wrote, not a book they scanned, and not marks on a book they scanned, corrected, checked answers on or sent to the AI. The Student role is kept for published results (Phase 5).

- Swagger: <http://localhost:5080/swagger> (development only)
- Password-reset emails are written to `backend\GradeX.API\App_Data\mail` in development instead of being sent.
- Different SQL Server: `dotnet user-secrets set "ConnectionStrings:GradeX" "Server=...;Database=GradeX_DB;..." --project backend\GradeX.API`
- Uploaded question papers are stored encrypted in `backend\GradeX.API\App_Data\documents`. Set `Storage:Path` to keep them elsewhere, and back that folder up with the database.
- Question papers are read on this server with PdfPig and Tesseract OCR (Windows x64). They are read without any outside service. Try it with [documentation/samples](documentation/samples).
- Answer books are read on this server too: page images with PDFtoImage, barcodes with ZXing.Net, covers with Tesseract. Values below 85% confidence go to a person. The barcode on every inside page is compared with the cover. Scans are stored encrypted beside the question papers. Try it with the sample answer books and barcode list in [documentation/samples](documentation/samples).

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
