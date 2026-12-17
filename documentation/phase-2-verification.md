# Phase 2: how to verify

Start both servers as described in the [README](../README.md) and sign in as Super Admin or Exam Admin. Only a Super Admin can create the examiner accounts used in step 12.

| # | Do this | Expect |
|---|---|---|
| 1 | Sessions: add `2026-2027` | Listed as active |
| 2 | Technologies & trades: add code `CIVIL`, then add it again | The second is refused in the form |
| 3 | Subjects: add one with maximum and passing marks, and choose its technology | Listed with its technology |
| 4 | Examinations: create one, add the technology and its subjects | Status Draft |
| 5 | Schedule it, then open registration | Status Scheduled, registration Open |
| 6 | Official roll numbers: download the template, fill it in, import it | Any wrong line is named and nothing is imported; a correct file imports completely |
| 7 | Candidates: add one, then register with another person's roll number | Refused, naming the official owner of the number |
| 8 | Register with the correct roll number, or use Register everyone | Registered for all subjects of the technology |
| 9 | Papers: create one, add a part with 7 questions and "Questions to attempt" 5 | "Attempt any 5 out of 7"; Approve stays disabled until the marks add up |
| 10 | Approve the paper | Questions are locked; New version appears |
| 11 | Answer key and Marking rubric tabs: start, fill in each question, approve | Approve stays disabled until every question is complete; Papers then shows "Ready" |
| 12 | Examiner assignments: assign an examiner, then allocate answer books | Books are allocated up to the workload |
| 13 | Open the candidate | Each subject shows its own examiner |
| 14 | Sign in as the examiner | Only Dashboard, My assignments and My account in the menu |
| 15 | Start the examination before every subject has an approved, dated paper | Refused with the reason |

## The official roll number file

CSV with this header. `TechnologyCode` is the code from Technologies & trades.

```csv
RollNumber,RegistrationNumber,CandidateName,FatherName,TechnologyCode
241056,2024-CIV-001,Ahmed Raza,Muhammad Raza,CIVIL
```

## Automated coverage

- **Unit:** attempt rules, choices and mark totals, examination life cycle, versions, CSV reading.
- **API:** roll number checks, bulk registration, paper locking, key and rubric approval, evaluation package, new versions, independent subject assignments, workload, concurrent edits, permissions.
- **Angular:** form dialog, time display, question numbering, interceptors and guards.
