# API reference

Swagger at `/swagger` is the complete reference. Send `Authorization: Bearer <accessToken>` except where marked anonymous.

## Signing in

```http
POST /api/auth/login
{ "username": "superadmin", "password": "..." }

200 { "nextStep": "verify", "mfaToken": "eyJ..." }      // "enroll" on first sign-in
```

```http
POST /api/auth/mfa/verify
{ "mfaToken": "eyJ...", "code": "123456" }

200 { "accessToken": "eyJ...", "accessTokenExpiresAt": "2026-12-17T14:10:00Z", "idleTimeoutMinutes": 30,
      "user": { "id": 1, "username": "superadmin", "fullName": "System Administrator",
                "roles": ["Super Admin"], "permissions": ["Users.View"], "mustChangePassword": false } }
Set-Cookie: gradex_refresh=...; HttpOnly; Secure; SameSite=Strict; Path=/api/auth
```

## Endpoints

| Method and path | Permission |
|---|---|
| POST `/api/auth/login`, `/mfa/enroll`, `/mfa/enroll/confirm`, `/mfa/verify`, `/mfa/recovery` | Anonymous |
| POST `/api/auth/refresh`, `/logout`, `/forgot-password`, `/reset-password` | Anonymous |
| GET `/api/auth/me`; POST `/api/auth/change-password`, `/mfa/recovery-codes` | Signed in |
| GET `/api/dashboard` | Dashboard.View |
| GET `/api/users`, `/api/users/{id}` | Users.View |
| POST `/api/users` | Users.Create (Super Admin only) |
| PUT `/api/users/{id}` | Users.Edit |
| PUT `/api/users/{id}/status`; POST `/api/users/{id}/unlock` | Users.ChangeStatus |
| PUT `/api/users/{id}/roles` | Users.AssignRoles |
| POST `/api/users/{id}/reset-password` | Users.ResetPassword |
| POST `/api/users/{id}/reset-mfa` | Users.ResetMfa |
| GET `/api/users/{id}/activity` | Users.ViewActivity |
| GET `/api/users/{id}/permissions` | Users.View |
| PUT `/api/users/{id}/permissions` `{ codes }` | Users.ManagePermissions (Super Admin only) |
| DELETE `/api/users/{id}` (only an account that never worked; else 422) | Users.Delete (Super Admin only) |
| GET `/api/front-pages?search=&status=`, `/api/front-pages/summary`, `/api/front-pages/{id}`, `/api/front-pages/{id}/image` | FrontPages.View |
| POST `/api/front-pages` (multipart `file`, JPG or PNG, 15 MB), `/api/front-pages/{id}/save`, `/api/front-pages/{id}/cancel` | FrontPages.Scan |
| GET `/api/workflow/front-page/{id}/submission` (the answer book open for a saved front page, 404 when none), `/api/workflow/question-paper/{subjectCode}?examinationName=` (204 when none), `/api/workflow/question-papers/{id}`, `/api/workflow/question-papers/{id}/file`, `/api/workflow/submissions?search=&status=`, `/api/workflow/submissions/{id}` | Checking.View |
| POST `/api/workflow/front-page` (multipart `file`), `/api/workflow/front-page/{id}/confirm`, `/api/workflow/front-page/{id}/start`, `/api/workflow/question-paper/{subjectCode}` (multipart `file`, `examinationName`, `replace`), `/api/workflow/question-papers/{id}/confirm`, `/api/workflow/answer-pages/{answerBookId}` (multipart `files`), PUT `/api/workflow/submissions/{id}/pages/order`, POST `/api/workflow/submissions/{id}/pages/{pageId}/delete`, `/send`, `/cancel` | Checking.Upload |
| GET `/api/workflow/submissions/{id}/pages/{pageId}/image?thumbnail=` | Checking.View or Evaluations.Approve |
| GET `/api/workflow/submissions/{id}/marking` | Checking.Mark or Evaluations.Approve |
| PUT `/api/workflow/submissions/{id}/marks`, POST `/api/workflow/submissions/{id}/submit` | Checking.Mark |
| GET `/api/workflow/approvals`, POST `/api/workflow/submissions/{id}/approve`, `/api/workflow/submissions/{id}/send-back` | Evaluations.Approve (Super Admin only) |
| GET `/api/roles`, `/api/roles/{id}`, `/api/permissions` | Roles.View |
| GET `/api/roles/options` | Users.View or Roles.View |
| PUT `/api/roles/{id}` | Roles.Manage |
| POST `/api/roles` | Always 422: GradeX has two staff roles |
| PUT `/api/roles/{id}/permissions` | Roles.ManagePermissions |
| GET `/api/audit-logs`, `/api/audit-logs/actions` | AuditLogs.View |
| GET `/api/academics/options` | Academics, Examinations, Candidates or Papers.View |
| GET, POST `/api/sessions`, `/technologies`, `/subjects`; PUT `.../{id}` | Academics.View / Manage |
| GET `/api/examinations`, `/{id}/schedule`; GET `/{id}`, `/options` also for related View permissions | Examinations.View |
| GET `/api/examinations/overview` (dashboard figures), `/{id}/readiness` (the nine activation conditions) | Examinations.View |
| POST `/api/examinations`; PUT `/{id}`, `/{id}/status`, `/{id}/registration`, `/{id}/technologies/{technologyId}` | Examinations.Manage |
| GET `/api/examinations/{id}/official-roll-numbers`, `/{id}/roll-numbers/{rollNumber}` (look up) | Candidates.View |
| POST `/api/examinations/{id}/official-roll-numbers` (Excel or CSV; form field `validOnly`), `/{id}/roll-numbers/{rollNumber}/register`, `/{id}/register-official?addMissingSubjects=`; DELETE `/api/official-roll-numbers/{id}` | Candidates.Manage |
| GET `/api/paper-uploads`, `/{id}`, `/{id}/history`, `/{id}/pages/{page}` (PNG), `/{id}/original` (audited) | Papers.View |
| POST `/api/paper-uploads` (multipart `file`, optional `paperId`), `/{id}/read`, `/{id}/discard`; PUT `/{id}/fields` | Papers.Manage |
| POST `/api/paper-uploads/{id}/verify` | Papers.Manage and Examinations.Manage |
| POST `/api/paper-versions/{id}/extract-questions`, `/confirm-structure`, `/api/questions/{id}/verify` | Papers.Manage |
| PUT `/api/rubrics/{id}/instructions` | Rubrics.Manage |
| GET `/api/candidates`, `/{id}`, `/api/registrations`, `/api/registrations/lookup` | Candidates.View |
| POST `/api/candidates`, `/api/registrations`, `/api/registrations/{id}/cancel`; PUT `/api/candidates/{id}`, `/api/registrations/{id}/subjects` | Candidates.Manage |
| GET `/api/papers`, `/api/papers/{id}`, `/api/paper-versions/{id}` | Papers.View |
| POST `/api/papers`, `/api/papers/{id}/versions`, `/api/paper-versions/{id}/parts`, `/api/paper-parts/{id}/questions` | Papers.Manage |
| PUT `/api/papers/{id}`, `/api/paper-versions/{id}`; PUT, DELETE `/api/paper-parts/{id}`, `/api/questions/{id}` | Papers.Manage |
| PUT `/api/papers/{id}/schedule` | Examinations.Manage |
| POST `/api/paper-versions/{id}/submit`, `/withdraw`; GET `/history` | Papers.Manage; Papers.View |
| POST `/api/paper-versions/{id}/approve`, `/reject` | Papers.Approve, and not a maker of the version |
| GET, POST `/api/paper-versions/{id}/answer-keys`; GET `/api/answer-keys/{id}`; PUT `/api/answer-keys/{id}/questions/{questionId}` | AnswerKeys.View / Manage |
| POST `/api/answer-keys/{id}/submit`, `/withdraw`; GET `/history` | AnswerKeys.Manage; AnswerKeys.View |
| POST `/api/answer-keys/{id}/approve`, `/reject` | AnswerKeys.Approve, and not a maker of the version |
| GET `/api/answer-keys/{id}/files`; GET `/api/answer-key-files/{id}`, `/{id}/pages/{n}`, `/{id}/original` (audited) | AnswerKeys.View |
| POST `/api/answer-keys/{id}/files` (multipart `file`: PDF, JPG or PNG up to 20 MB; draft key only); POST `/api/answer-key-files/{id}/read` | AnswerKeys.Manage; the uploader becomes a maker of the version |
| POST `/api/answer-key-files/{id}/use` `{ answers: [{ suggestionId, text, numericalAnswer, unit, checked }] }` → `{ used }`; `checked` is required below 85% confidence | AnswerKeys.Manage, draft key only |
| The same paths with `rubrics` | Rubrics.View / Manage / Approve |
| GET `/api/approvals` | Papers, AnswerKeys or Rubrics.Approve; lists only those kinds |
| GET `/api/papers/{id}/evaluation-package` | Rubrics.View and AnswerKeys.View |
| GET `/api/scanning/dashboard`, `/batches`, `/batches/options`, `/batches/{id}` | Scanning.View |
| POST `/api/scanning/batches`, `/batches/{id}/open`, `/batches/{id}/close`; PUT `/batches/{id}` (draft only) | Scanning.Manage |
| POST `/api/scanning/batches/{id}/first-pages` (multipart `files`): step 1, every page starts one book | Scanning.Manage |
| POST `/api/scanning/batches/{id}/answer-piles` (multipart `files`): step 2, pages of many books, sorted by their barcode in the background | Scanning.Manage |
| POST `/api/answer-books/{id}/answer-pages` (multipart `files`): step 2 for one book; pages are added after those it has | Scanning.Manage |
| GET `/api/scanning/batches/{id}/answer-pages` (piles and pages without a book), `/api/scanning/unmatched-pages/{id}/image` | Scanning.View |
| POST `/api/scanning/batches/{id}/sort-again` → `{ placed }`; `/api/scanning/unmatched-pages/{id}/place` `{ answerBookId, reason }`; `/set-aside` `{ reason }` | Scanning.Manage |
| POST `/api/scanning/batches/{id}/files` (multipart `files`, optional `combineImages`): older single upload of whole books, kept in the API only | Scanning.Manage |
| GET `/api/scanning/barcodes?examinationId=&status=&search=`, `/barcodes/summary` | Scanning.View or BarcodeInventory.Manage |
| POST `/api/scanning/barcodes/import` (multipart `examinationId`, `file`), `/barcodes/range`, `/barcodes/{id}/void` | BarcodeInventory.Manage |
| GET `/api/answer-books`, `/{id}`, `/{id}/pages`, `/{id}/history`, `/{id}/checklist`, `/ready` | Scanning.View |
| GET `/api/answer-books/{id}/pages/{pageId}/thumbnail`, `/image`, `/{id}/cover/{field}/image`, `/{id}/barcodes/{barcodeId}/image`, `/{id}/files/{fileId}/original` (audited) | Scanning.View |
| POST `/api/answer-books/{id}/reprocess`, `/{id}/pages/{pageId}/classification`, `/{id}/inventory`; PUT `/{id}/barcode`, `/{id}/cover` | Scanning.Manage |
| POST `/api/answer-books/{id}/verify` (check the records again) | Scanning.Manage or AnswerBooks.ResolveExceptions |
| GET `/api/answer-books/approval-queue`; POST `/{id}/approve`, `/{id}/reject`, `/{id}/return`, `/ready/hand-over?paperId=` | AnswerBooks.Approve, and not a maker of the book |
| GET `/api/answer-book-exceptions`, `/summary`, `/{id}` | Scanning.View |
| POST `/api/answer-book-exceptions/{id}/accept` | AnswerBooks.ResolveExceptions; critical ones AnswerBooks.ResolveCritical |
| GET `/api/evaluations?search=&examinationId=&paperId=&stage=`, `/service`, `/{answerBookId}/report` | Evaluations.View |
| POST `/api/evaluations/run-waiting?paperId=`, `/{answerBookId}/run` | Evaluations.Run |
| GET `/api/evaluations/{answerBookId}/reading`, `/{answerBookId}/reading/pages/{n}` (inside pages only, barcode covered) | Evaluations.View or Evaluations.Run |
| PUT `/api/evaluations/{answerBookId}/reading/answers/{readAnswerId}` `{ status, questionId, transcript, reason }`; POST `/{answerBookId}/reading/send` | Evaluations.Run |
| GET `/api/evaluations/settings` | Evaluations.View or Evaluations.Configure |
| PUT `/api/evaluations/settings` `{ reliableConfidence: 0.85, autoConfirmMappings: true }` | Evaluations.Configure |
| POST `/api/evaluations/{answerBookId}/accept-checks` `{ reason }` (books at Needs correction) | Evaluations.Run |
| GET `/api/marking?search=&filter=` (`toCheck`, `approved`, `returned`), `/{answerBookId}`, `/{answerBookId}/pages/{number}` | Evaluations.Mark (Exam Admin, Super Admin) |
| PUT `/api/marking/{answerBookId}/questions/{questionId}` (check or change a mark) | Evaluations.Mark |
| POST `/api/marking/{answerBookId}/approve` `{ comment }`, `/{answerBookId}/reject` `{ reason }` | Evaluations.Approve (Super Admin only), never on a book you worked on or gave or checked marks on |
| GET `/api/results/approved-subject-marks?examinationId=&technologyId=&subjectId=&search=` | Results.View |
| GET `/api/results/examinations/{id}/subject-progress?technologyId=`, `/api/results/registrations/{id}/subject-marks` | Results.View |
| GET `/api/results/batches?examinationId=&status=`, `/batches/{id}`, `/batches/{id}/candidates?search=&status=`, `/batches/{id}/candidates/{candidateResultId}`, `/batches/{id}/exceptions?category=&search=` | Results.View |
| POST `/api/results/batches` `{ examinationId, technologyId }` | Results.Compile |
| POST `/api/results/batches/{id}/recompile` `{ candidateResultIds, rowVersion }`, `/validate`, `/discard` `{ reason, rowVersion }`; GET `/export` (CSV) | Results.Compile |
| GET `/health` | Anonymous |

Approve endpoints take `{ "rowVersion": "...", "comment": "optional" }`; the comment is kept in the history.

## Example: from uploaded paper to examination

```http
POST /api/paper-uploads            (multipart: file=MATH-113.pdf)
→ 200 { "id": 12 }

GET /api/paper-uploads/12          (repeat until status is needsReview or failed)
→ { "status": "needsReview", "pageCount": 2, "isComplete": false,
    "outcome": "This creates a new examination and opens its registration.",
    "fields": [
      { "field": "totalMarks", "value": "100", "extractedValue": "100", "confidence": 0.95,
        "page": 1, "evidence": "Maximum Marks: 100", "isConfirmed": false, "needsReview": false, "issue": null, "enteredByPerson": false, "note": null },
      { "field": "subjectCode", "value": "CIT-214", "extractedValue": null, "isConfirmed": true, "needsReview": false, "issue": null, "enteredByPerson": true,
        "note": "New subject: CIT-214 Computer Applications (100 marks, passing 40) is added to the official records when you save." },
      { "field": "centres", "value": null, "confidence": null, "needsReview": true, "issue": "This was not found on the paper. Enter it.", "enteredByPerson": false, "note": null } ],
    "rowVersion": "AAAAAAAAB9E=" }

(The subject code is shown after a person typed it: session, technology and subject code are never read from the paper.)

PUT /api/paper-uploads/12/fields
{ "fields": [ { "field": "centres", "value": "All centres", "isConfirmed": true } ], "rowVersion": "AAAAAAAAB9E=" }
→ 204

POST /api/paper-uploads/12/verify   { "rowVersion": "AAAAAAAAB9I=" }
→ 200 { "examinationId": 3, "paperId": 7, "paperVersionId": 9 }

POST /api/paper-versions/9/extract-questions   { "rowVersion": "..." }
→ 200 { "questions": 20 }
```

## Example: create a user

```http
POST /api/users
{ "username": "bilal.a", "fullName": "Bilal Ahmed", "email": "bilal@example.com", "phoneNumber": null, "roleIds": [4] }

201 { "userId": 12, "username": "bilal.a", "temporaryPassword": "..." }   // shown once
```

## Example: register a candidate

```http
POST /api/registrations
{ "examinationId": 1, "candidateId": 1, "rollNumber": "241058", "examinationSubjectIds": null }   // null: all subjects

422 { "title": "Roll number 241058 officially belongs to registration number 2024-CIV-058, not 2024-CIV-001." }
200 { "id": 1 }
```

## Example: add seven questions, attempt any five

```http
POST /api/paper-versions/1/parts
{ "title": "Part I: Short Questions", "maximumMarks": 20, "attemptCount": 5 }

POST /api/paper-parts/1/questions
{ "number": "1", "text": "Differentiate...", "answerType": "numerical", "maximumMarks": 4, "count": 7 }
```

## Example: marking rules for a question

```http
PUT /api/rubrics/1/questions/1
{ "points": [ { "description": "Correct method", "marks": 2 }, { "description": "Correct result with unit", "marks": 2 } ],
  "partialMarkingRules": null, "alternativeMethods": [], "commonMistakes": ["Missing unit"],
  "numericalTolerance": 0.05, "toleranceType": "absolute", "rowVersion": null }

204
```

## Example: approve with two people

```http
POST /api/paper-versions/1/submit      // the maker
{ "rowVersion": "AAAAAAAAB9E=" }
204

POST /api/paper-versions/1/approve     // the maker again
{ "rowVersion": "AAAAAAAAB9I=" }
422 { "title": "You created, edited or submitted this version, so another person must review it." }

POST /api/paper-versions/1/reject      // someone else
{ "rowVersion": "AAAAAAAAB9I=", "reason": "Question 2 repeats question 1." }
204

GET /api/paper-versions/1/history
200 { "isOwnWork": false, "events": [ { "id": 5, "type": "rejected", "userName": "Umar Farooq", "occurredAt": "...", "description": "Rejected", "comment": "Question 2 repeats question 1." }, ... ] }
```

## Example: scan, check and approve an answer book

```http
POST /api/scanning/barcodes/range
{ "examinationId": 3, "prefix": null, "first": 123456789, "last": 123456798, "width": 9, "centre": "Lahore-01" }
200 { "added": 10, "alreadyListed": 0, "failed": 0, "problems": [] }

POST /api/scanning/batches
{ "examinationId": 3, "paperId": 7, "technologyId": 2, "centre": "Lahore-01", "scanDate": "2026-12-18", "description": null }
200 { "id": 1 }

POST /api/scanning/batches/1/open
204

POST /api/scanning/batches/1/files      (multipart: files=book-0001.pdf, files=notes.docx, combineImages=false)
200 { "accepted": 1, "failed": 1, "files": [
      { "fileName": "book-0001.pdf", "sizeBytes": 1696886, "pageCount": 10, "answerBookId": 1, "answerBookCode": "AB-2026-000001", "error": null },
      { "fileName": "notes.docx", "sizeBytes": 11520, "pageCount": 0, "answerBookId": null, "answerBookCode": null, "error": "Upload a PDF, JPG or PNG file." } ] }

GET /api/answer-books/1                 (repeat until the status is no longer processing)
200 { "code": "AB-2026-000001", "status": "coverVerificationPending", "barcodeSerial": "123456789", "barcodeValidation": "valid",
      "rollNumber": "241056", "pageCount": 10, "writtenPages": 5, "blankPages": 5, "unaccountedPages": 0, "rowVersion": "AAAAAAAAC1E=", ... }

PUT /api/answer-books/1/cover
{ "fields": [ { "field": "examDate", "value": "15-06-2026", "isConfirmed": true },
              { "field": "technology", "value": "Civil Technology", "isConfirmed": true } ],
  "reason": "Typed as written on the cover.", "rowVersion": "AAAAAAAAC1E=" }
204

GET /api/answer-books/1/checklist
200 { "status": "verified", "allPassed": true, "isMaker": false, "canApprove": true, "blocker": null,
      "items": [ { "number": 1, "title": "Original scan stored unchanged", "passed": true, "detail": "..." }, ... ] }

POST /api/answer-books/1/approve        // by the operator who scanned it
{ "comment": null, "rowVersion": "AAAAAAAAC1I=" }
403 { "title": "You worked on this answer book, so someone else must approve it." }

POST /api/answer-books/1/approve        // by a second person
200 { "status": "readyForEvaluation" }   // or "approved" until the paper's answer key and rubric are approved
```

Exam dates on the cover are day-month-year. Cover fields are `rollNumber`, `rollNumberInWords`, `examinationName`, `examDate`, `subjectName`, `subjectCode`, `technology`, `paperType`, `candidateSignature`, `superintendentSignature`, `marksTable` and `barcodeSerial`. Changing a value that was read needs a `reason`; confirming it does not.

## Example: Physical Examination Control

```http
GET /api/marking/1
200 { "code": "AB-2026-000001", "canMark": true, "blocker": null, "stage": "awaitingApproval", "problems": [], "lastRejection": null, "recommendedTotal": 16, "currentTotal": 0, "maximumMarks": 20,
      "questions": [ { "id": 1, "number": "1", "maximumMarks": 4, "attemptRule": "Attempt any 3 out of 4",
        "recommendation": { "id": 9, "pages": [2], "transcript": "...", "recommendedMarks": 3, "needsReview": false,
          "criteria": [ { "description": "Gives the general form", "maximumMarks": 2, "marks": 2, "reason": "..." } ] }, "mark": null } ] }

PUT /api/marking/1/questions/1
{ "marks": 4, "reason": null, "feedback": "Well done.", "recommendationId": 9 }
422 { "title": "Say why your mark differs from the recommended 3." }

POST /api/marking/1/approve
{ "comment": null }
200 { "totalMarks": 16 }                 // final and locked

POST /api/marking/2/reject
{ "reason": "Page 4 is missing from the scan." }
204                                       // the book stands at "returned" until evaluated again

POST /api/marking/3/approve             // by someone who scanned or evaluated book 3
422 { "title": "You worked on this answer book (scanning it, or sending it to or checking it for the AI), so someone else must approve its marks." }
```

Send the `recommendationId` you were shown; if the book was evaluated again in between, the answer is 409.

Send back the `rowVersion` you read when changing or approving a record. If someone else changed it in between, the answer is 409.

Lists accept `page` and `pageSize` (up to 100) and return `{ items, page, pageSize, totalCount }`.

## Example: compile and validate results

```http
POST /api/results/batches
{ "examinationId": 1, "technologyId": null }
201 { "id": 3 }

GET /api/results/batches/3
200 { "number": "RES-2026-00003", "status": "draft", "candidates": 2, "completed": 1, "pending": 1, "exceptions": 1, "validationPassed": false,
      "checks": [ { "key": "subjectMarks", "label": "...", "records": 2, "failed": 1 }, ... ],
      "ruleNote": "Provisional: marks and percentage only. Pass, fail and grades follow once the official PBTE result rules are configured." }

POST /api/results/batches
{ "examinationId": 1, "technologyId": null }
409 { "title": "Batch RES-2026-00003 already covers these candidates. Recompile it, or discard it first." }
```

## Example: scan and save a front page

```http
POST /api/front-pages            (multipart/form-data, file=front.jpg)
201 { "id": 7, "number": "FP-2026-00007", "status": "review", "readError": null, "canChange": true, "rowVersion": "AAAAAAAAB9E=",
      "fields": [ { "field": "barcode", "extractedValue": "123456789", "confidence": 0.99, "state": "read", "value": "123456789" },
                  { "field": "rollNumber", "extractedValue": "402117", "confidence": 0.62, "state": "unclear" },
                  { "field": "candidateName", "extractedValue": null, "confidence": 0, "state": "missing",
                    "evidence": "Read from the handwriting after \"Candidate's Name\"." }, ... ] }

POST /api/front-pages/7/save
{ "fields": [ { "field": "barcode", "value": "123456789", "checked": false },
              { "field": "rollNumber", "value": "402117", "checked": true }, ... ],
  "sameRollAndSubjectAccepted": false, "rowVersion": "AAAAAAAAB9E=" }
200 { "status": "saved", "canChange": false, ... }
```

400 lists problems per field (`errors.rollNumber`, `errors.examDate` ...). 409: the same image is already open or saved, the barcode or serial was saved before, or the roll number and subject were saved before (save again with `sameRollAndSubjectAccepted: true` only for a different examination).

## Example: check an answer book in three steps

```http
POST /api/workflow/front-page                       (multipart/form-data, file=front.jpg)
201 { "id": 7, "number": "FP-2026-00007", "status": "review", "fields": [ ... ], "rowVersion": "AAAAAAAAB9E=" }

POST /api/workflow/front-page/7/confirm
{ "fields": [ { "field": "rollNumber", "value": "482915", "checked": true }, { "field": "subjectCode", "value": "CIT-214", "checked": false }, ... ],
  "sameRollAndSubjectAccepted": false, "rowVersion": "AAAAAAAAB9E=" }
200 { "id": 3, "number": "SUB-2026-00003", "status": "draft", "rollNumber": "482915", "subjectCode": "CIT-214", "questionPaper": null,
      "pages": [], "canSend": false, "sendBlocker": "Upload the inside answer pages first.", ... }

POST /api/workflow/question-paper/CIT-214           (multipart/form-data, file=paper.pdf, examinationName=DAE Annual Examination 2026)
202 { "id": 2, "number": "QP-2026-00002", "status": "reading", ... }
GET  /api/workflow/question-papers/2                -> "status": "review", "questions": [ { "id": 15, "number": "1", "marks": 5, "confidence": 0.72, ... } ]
POST /api/workflow/question-papers/2/confirm
{ "questions": [ { "id": 15, "text": "Define ...", "marks": 5, "checked": true }, ... ], "instructions": null, "rowVersion": "..." }
200 { "status": "ready", "totalMarks": 60, ... }

POST /api/workflow/answer-pages/3                   (multipart/form-data, files=pages.pdf)
200 { "pages": [ { "id": 11, "pageNumber": 2 }, { "id": 12, "pageNumber": 3 } ], "canSend": true, ... }
POST /api/workflow/submissions/3/send               { "rowVersion": "..." }
200 { "status": "queued", ... }                     -> later "marked"

GET  /api/workflow/submissions/3/marking            (no roll number)
200 { "number": "SUB-2026-00003", "basis": "Marked by the AI from the questions of the paper only ...", "questions": [ { "questionId": 15, "maximumMarks": 5,
      "ai": { "marks": 3, "reviewReason": "Marked without an approved answer key. ..." }, "checked": null } ], "aiTotal": 3, "maximumMarks": 60, ... }
PUT  /api/workflow/submissions/3/marks              { "marks": [ { "questionId": 15, "marks": 2, "reason": "The example is wrong." } ], "rowVersion": "..." }
POST /api/workflow/submissions/3/submit             { "rowVersion": "..." }    -> "awaitingApproval"
POST /api/workflow/submissions/3/approve            { "rowVersion": "..." }    (another Super Admin) -> "approved", "finalMarks": 2
```

400: a changed mark without a reason, or an unclear question not ticked. 409: the subject already has a question paper (send `replace=true`), or a page is already in the book. 422: pages of a book with the AI, a page that looks like a front page, sending without pages or a confirmed paper, or an approver who worked on the book.

## Errors

Errors use the problem-details format; `title` is safe to show to users.

| Status | Meaning |
|---|---|
| 400 | Validation failed; `errors` lists messages by field |
| 401 | Not signed in, or the session has ended |
| 403 | Permission missing |
| 404 | Not found |
| 409 | Duplicate, or changed by someone else since it was loaded |
| 422 | A business rule does not allow it |
| 429 | Too many attempts from this address |
