# Phase 2: how to verify

Start both servers as described in the [README](../README.md). You need four accounts, created by the Super Admin under Users:

| Account | Role | Does |
|---|---|---|
| Maker | Exam Admin with the *Papers* duty | Uploads, checks, registers, writes the key and rubric |
| Checker | Exam Admin with the *Papers* duty (a second person) | Approves the paper, the answer key and the rubric |
| Control | Exam Admin with the *Physical Control approval* duty | Needed before activation; approves marks in Phase 4 |

Nobody can approve their own work, not even a Super Admin, so the approvals need these other people.

**Before you start**, as Super Admin or Exam Admin, add the official records the sample paper refers to: session `2025-2026` (1 Sep 2025 to 31 Aug 2026), technology `CIT` Civil Technology, and subject `MATH-113` Applied Mathematics-I (maximum 100, passing 40) for Civil Technology.

## The acceptance workflow

| # | Do this | Expect |
|---|---|---|
| 1 | As the maker: Examinations, **Upload question paper**. Choose a Word file, then [sample-question-paper.pdf](samples/sample-question-paper.pdf) | The Word file is refused. The PDF shows a preview, its name, size and format |
| 2 | **Upload and read** | The reading steps show, then the form fills in by itself (a few seconds; a scan takes longer) |
| 3 | Look at the form | Each value shows its confidence and the line it came from; click one to see that page beside the form. *Candidate scope or centres* is highlighted: it is not on the paper |
| 4 | Enter `All centres`, **Save draft**, **View extraction history**, then **Save examination and continue** | The history lists every value read and your edit. The examination is created, scheduled with registration open, and the paper opens |
| 5 | Examinations, the new examination, **Official roll numbers**: import a file with a wrong technology code and a duplicate roll number | Nothing is saved; each wrong row is listed with its reason. Tick *Import the correct rows…* and import again: the correct rows are saved, and **Download rows to correct** gives the rest |
| 6 | **Register one candidate**: look up a roll number from the file, then one that is not on it | The candidate's technology, centre, subjects and the shared paper are shown; **Register candidate** registers them. The unknown roll number is refused |
| 7 | On the paper: **Extract questions** | Three parts: attempt all (5 × 2), any 5 of 7 (× 4), any 2 of 3 (× 15). Formula questions are flagged; the original is shown beside the questions |
| 8 | **Mark as checked** each flagged question, then **Confirm questions**, then **Submit for approval** | Submit stays disabled until the questions are confirmed |
| 9 | As the checker: Approvals, the paper, **Approve paper** with a comment | The comment appears in the history |
| 10 | As the maker: Answer key tab, fill in each question (including partial marks), submit. Marking rubric tab: add subject instructions, then for each question criteria with evidence, partial credit and zero-mark conditions; submit | Submit stays disabled until every question is complete |
| 11 | The checker approves the answer key and the rubric | The maker cannot approve either |
| 12 | Examination, **Check and activate** | The conditions not yet met are listed with links: the paper needs a start time, and someone must hold the Physical Control duty |
| 13 | Set the paper's date and time, give the Control account its duty, then **Check again** and **Activate examination** | All nine conditions are met. The examination shows as Active and registration closes |

## The official roll number file

Excel (`.xlsx`, `.xls`) or CSV, with this header. `TechnologyCode` is the code from Technologies & trades; `Centre` and `SubjectCodes` (separated by semicolons) are optional.

```csv
RollNumber,RegistrationNumber,CandidateName,FatherName,TechnologyCode,Centre,SubjectCodes
241056,REG-241056,Ayesha Khan,Imran Khan,CIT,,MATH-113
```

## Automated coverage

- **Unit:** attempt rules, choices and mark totals, examination life cycle, versions, CSV reading, and the paper reader (heading details, confidence, parts, marks, subquestions, choices, review flags).
- **API:** the full upload-to-activation workflow above, upload checks and private storage, roll number checks, bulk import with valid rows only, centres and entered subjects, paper locking, separate approval and its history, evaluation package, readiness, concurrent edits, permissions.
- **Angular:** upload checks, the review form (confidence, flags, saving what a person checked, who may save), form dialog, approval panel, interceptors and guards.
