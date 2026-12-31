# Phase 2: how to verify

Start both servers as described in the [README](../README.md). You need four accounts, created by the Super Admin under Users:

| Account | Role | Does |
|---|---|---|
| Maker | Exam Admin | Uploads, checks, registers, writes the key and rubric |
| Checker | Super Admin (not the maker) | Approves the paper, the answer key and the rubric |

Nobody can approve their own work, not even a Super Admin, so the approvals need these other people.

**Before you start**, as Super Admin or Exam Admin, add the official records the sample paper refers to: session `2025-2026` (1 Sep 2025 to 31 Aug 2026), technology `CIT` Civil Technology, and subject `MATH-113` Applied Mathematics-I (maximum 100, passing 40) for Civil Technology. You may also skip this: a session, technology or subject you type that the records lack is added when you save the examination (a new subject asks for its passing marks).

## The acceptance workflow

| # | Do this | Expect |
|---|---|---|
| 1 | As the maker: Examinations, **Upload question paper**. Choose a Word file, then [sample-question-paper.pdf](samples/sample-question-paper.pdf) | The Word file is refused. The PDF shows a preview, its name, size and format |
| 2 | **Upload and read** | The reading steps show, then the form fills in by itself (a few seconds; a scan takes longer) |
| 3 | Look at the form | Each value shows its confidence and the line it came from; click one to see that page beside the form. *Session* is suggested from the records by the date. *Technology or trade*, *Subject code* and *Candidate scope or centres* are empty and say *Enter it from the paper*: GradeX never reads them |
| 4 | Enter Civil Technology, MATH-113 and `All centres`, tick the session, **Save draft**, **View extraction history**, then **Save examination and continue** | The history lists every value read and your edit. The examination is created, scheduled with registration open, and the paper opens |
| 5 | Examinations, the new examination, **Official roll numbers**: import a file with a wrong technology code and a duplicate roll number | Nothing is saved; each wrong row is listed with its reason. Tick *Import the correct rows…* and import again: the correct rows are saved, and **Download rows to correct** gives the rest |
| 6 | **Register one candidate**: look up a roll number from the file, then one that is not on it | The candidate's technology, centre, subjects and the shared paper are shown; **Register candidate** registers them. The unknown roll number is refused |
| 7 | On the paper: **Extract questions** | Three parts: attempt all (5 × 2), any 5 of 7 (× 4), any 2 of 3 (× 15). Formula questions are flagged; the original is shown beside the questions |
| 8 | **Mark as checked** each flagged question, then **Confirm questions**, then **Submit for approval** | Submit stays disabled until the questions are confirmed |
| 9 | As the checker: Approvals, the paper, **Approve paper** with a comment | The comment appears in the history |
| 10 | As the maker: Answer key tab, fill in each question (including partial marks), submit. Marking rubric tab: add subject instructions, then for each question criteria with evidence, partial credit and zero-mark conditions; submit | Submit stays disabled until every question is complete |
| 10a | Or, on the **Answer key** tab of a draft: **Upload answer key file** with the official answers (PDF, JPG or PNG) | It is read on this server. **Check answers** shows each answer found beside the page it came from and what the key says now. Answers under 85% confidence cannot be used until you tick *I checked it against the file*; questions with no answer found are listed to type in. **Use selected answers** writes them into the draft |
| 11 | The checker approves the answer key and the rubric | The maker cannot approve either, nor can whoever uploaded an answer key file to that version |
| 12 | Examination, **Check and activate** | The conditions not yet met are listed with links: the paper needs a start time, and marks must be checkable by an Exam Admin and approvable by a Super Admin |
| 13 | Set the paper's date and time, then **Check again** and **Activate examination** | All nine conditions are met. The examination shows as Active and registration closes |

## The official roll number file

Excel (`.xlsx`, `.xls`) or CSV, with this header. `TechnologyCode` is the code from Technologies & trades; `Centre` and `SubjectCodes` (separated by semicolons) are optional.

```csv
RollNumber,RegistrationNumber,CandidateName,FatherName,TechnologyCode,Centre,SubjectCodes
241056,REG-241056,Ayesha Khan,Imran Khan,CIT,,MATH-113
```

## Automated coverage

- **Unit:** attempt rules, choices and mark totals, examination life cycle, versions, CSV reading, and the paper reader (heading details, confidence, parts, marks, subquestions, choices, review flags), and the answer key reader (question paths such as 2(a)(i), inline answers, final values of numerical answers, lower confidence for repeated numbers and very short answers).
- **API:** the full upload-to-activation workflow above, upload checks and private storage, roll number checks, bulk import with valid rows only, centres and entered subjects, paper locking, separate approval and its history, evaluation package, readiness, concurrent edits, permissions, and answer key files (upload, duplicate refused, reading, low-confidence answers refused until checked, use in the draft, uploader cannot approve, nothing used after approval).
- **Angular:** upload checks, the review form (confidence, flags, saving what a person checked, who may save), answer key file checks and choosing answers, form dialog, approval panel, interceptors and guards.
