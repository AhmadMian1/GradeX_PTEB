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
| GET `/api/roles`, `/api/roles/{id}`, `/api/permissions` | Roles.View |
| GET `/api/roles/options` | Users.View or Roles.View |
| POST `/api/roles`; PUT `/api/roles/{id}` | Roles.Manage |
| PUT `/api/roles/{id}/permissions` | Roles.ManagePermissions |
| GET `/api/audit-logs`, `/api/audit-logs/actions` | AuditLogs.View |
| GET `/api/academics/options` | Academics, Examinations, Candidates or Papers.View |
| GET, POST `/api/sessions`, `/technologies`, `/subjects`; PUT `.../{id}` | Academics.View / Manage |
| GET `/api/examinations`, `/{id}/schedule`; GET `/{id}`, `/options` also for related View permissions | Examinations.View |
| POST `/api/examinations`; PUT `/{id}`, `/{id}/status`, `/{id}/registration`, `/{id}/technologies/{technologyId}` | Examinations.Manage |
| GET `/api/examinations/{id}/official-roll-numbers` | Candidates.View |
| POST `/api/examinations/{id}/official-roll-numbers` (CSV), `/{id}/register-official`; DELETE `/api/official-roll-numbers/{id}` | Candidates.Manage |
| GET `/api/candidates`, `/{id}`, `/api/registrations`, `/api/registrations/lookup` | Candidates.View |
| POST `/api/candidates`, `/api/registrations`, `/api/registrations/{id}/cancel`; PUT `/api/candidates/{id}`, `/api/registrations/{id}/subjects` | Candidates.Manage |
| GET `/api/papers`, `/api/papers/{id}`, `/api/paper-versions/{id}` | Papers.View |
| POST `/api/papers`, `/api/papers/{id}/versions`, `/api/paper-versions/{id}/parts`, `/api/paper-parts/{id}/questions` | Papers.Manage |
| PUT `/api/papers/{id}`, `/api/paper-versions/{id}`; PUT, DELETE `/api/paper-parts/{id}`, `/api/questions/{id}` | Papers.Manage |
| PUT `/api/papers/{id}/schedule` | Examinations.Manage |
| POST `/api/paper-versions/{id}/approve` | Papers.Approve |
| GET, POST `/api/paper-versions/{id}/answer-keys`; GET `/api/answer-keys/{id}`; PUT `/api/answer-keys/{id}/questions/{questionId}` | AnswerKeys.View / Manage |
| POST `/api/answer-keys/{id}/approve` | AnswerKeys.Approve |
| The same paths with `rubrics` | Rubrics.View / Manage / Approve |
| GET `/api/papers/{id}/evaluation-package` | Rubrics.View and AnswerKeys.View |
| GET `/api/assignments`, `/{id}`, `/{id}/books`, `/examiners` | Assignments.View |
| GET `/api/assignments/papers`; POST `/api/assignments`; PUT `/{id}`, `/{id}/status`; POST, DELETE `/{id}/books` | Assignments.Manage |
| GET `/api/assignments/mine` | Assignments.ViewOwn |
| GET `/health` | Anonymous |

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

## Example: allocate answer books

```http
POST /api/assignments/1/books
{ "fromRollNumber": null, "toRollNumber": null }

200 { "count": 20 }
```

Send back the `rowVersion` you read when changing or approving a record. If someone else changed it in between, the answer is 409.

Lists accept `page` and `pageSize` (up to 100) and return `{ items, page, pageSize, totalCount }`.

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
