# GradeX

AI-assisted examination management and answer-sheet evaluation for the Punjab Board of Technical Education (PBTE), Lahore.

**Status: Phase 3 of 5.** Done: foundation and security; examination management from an uploaded question paper (details and questions read on this server, then checked by a person), registration by roll number or bulk import, answer keys, marking rubrics, approval by a second person, examiner assignments and activation; answer-book scanning (batches, barcode inventory, cover reading, checks against PBTE records, page inventory, exceptions, approval by a second person, hand-over to evaluation). AI evaluation, moderation and results arrive in later phases.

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

- Swagger: <http://localhost:5080/swagger> (development only)
- Password-reset emails are written to `backend\GradeX.API\App_Data\mail` in development instead of being sent.
- Different SQL Server: `dotnet user-secrets set "ConnectionStrings:GradeX" "Server=...;Database=GradeX_DB;..." --project backend\GradeX.API`
- Uploaded question papers are stored encrypted in `backend\GradeX.API\App_Data\documents`. Set `Storage:Path` to keep them elsewhere, and back that folder up with the database.
- Question papers are read on this server with PdfPig and Tesseract OCR (Windows x64). Nothing is sent to an outside service. Try it with [documentation/samples](documentation/samples).
- Answer books are read on this server too: page images with PDFtoImage, barcodes with ZXing.Net, covers with Tesseract. Values below 85% confidence go to a person. Scans are stored encrypted beside the question papers. Try it with the sample answer books and barcode list in [documentation/samples](documentation/samples).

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
| `backend/GradeX.AI` | Reading question papers (file checks, page images, text and OCR, the rule-based reader of details and questions) and answer books (pages, barcode, cover) |
| `backend/GradeX.API` | Controllers, authentication, middleware |
| `frontend/gradex-angular` | Angular app |
| `database/GradeX_DB.sql` | Migration script for production, safe to run repeatedly. With sqlcmd, pass `-I`. |
| `deployment` | Developer setup, publishing, configuration example |
| `documentation` | [Architecture](documentation/architecture.md), [API](documentation/api.md), checks for [Phase 1](documentation/phase-1-verification.md), [Phase 2](documentation/phase-2-verification.md) and [Phase 3](documentation/phase-3-verification.md) |
| `tests` | Unit and integration tests |

Deployment is described in [deployment/README.md](deployment/README.md).
