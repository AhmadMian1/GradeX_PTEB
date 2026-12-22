# Phase 4 checks

AI evaluation, the examiner's marking and the evaluation report. Do the [Phase 3 checks](phase-3-verification.md) first, so that an approved answer book exists for a paper with an approved answer key and rubric.

You need an Exam Admin, a Scanning Operator and an Examiner account, and the AI key described in the [README](../README.md#turn-on-ai-evaluation). Steps 1 to 4 and marking from the pages work without a key.

| # | Do | Expect |
|---|---|---|
| 1 | Open **Papers, keys & rubrics** and a paper | Three tabs side by side: **Question paper**, **Answer key**, **Marking rubric** |
| 2 | Upload a scanned answer book and open it | It opens on **First page scanner**: the scanned first page beside the form filled from it (serial number, roll number, name from the registration, date, technology, subject) |
| 3 | **Answer pages** | Every page in order. Where pages have barcodes, each says whether it belongs to this booklet |
| 4 | Scan a booklet with one sheet from another booklet | The book is held: "Page 4 carries barcode …, not the booklet's …". If the barcodes carry page numbers, missing pages are named |
| 5 | Approve a book as a second person, then open its **AI evaluation** tab | Waiting, then *AI is marking*; the page refreshes itself. Then each question shows the answer as read, its pages, marks and a reason per rubric point, and feedback |
| 6 | **AI evaluation** in the menu | Counts for each stage, search and filters. *Evaluate waiting books* sends books that have not been evaluated |
| 7 | As a Super Admin, assign the paper to the examiner and allocate the book (**Examiner assignments**) | It appears in the examiner's **My marking**, by code only: no name, roll number or serial number |
| 8 | As the examiner, open it and choose **Confirm AI mark and go on** | The mark is saved and the next question opens on the page of its answer |
| 9 | Change a mark without a reason | Refused: "Say why your mark differs from the recommended …" |
| 10 | Mark every question, **Submit marks** | The button works only once every question has a mark. After that nothing can be changed |
| 11 | As the Exam Admin, open the report and **Print report** | Identity, pages, every question with the examiner's mark and the AI's, total and pass or fail. It says *Provisional* |

The database refuses changes behind the application's back:

```sql
UPDATE MarkRecommendations SET RecommendedMarks = 10;   -- refused by TR_MarkRecommendations_Immutable
UPDATE ExaminerMarks SET Marks = 10;                    -- refused once the book is submitted
```

## Judge the AI before relying on it

The automated tests use a stand-in for the AI service, so they prove the workflow, not the quality of the marks. Before real use, have experienced examiners mark a set of real answer books without seeing the recommendations, then compare. Include poor handwriting, Urdu answers and diagrams.

## Automated coverage

- **Unit** (`EvaluationTests`, `PageBarcodeTests`): the two requests and their answers, refusals and errors of the service, marks kept within the rubric, the best-of rule, covering barcodes, matching pages to their booklet, missing and repeated page numbers.
- **API** (`EvaluationTests`): hand-over to report, what is sent to the AI (no identity), failures and retries, marking rules, locking, permissions, replaced keys and rubrics.
- **Angular** (`evaluation.spec.ts`): confirming and changing marks, the order of questions, submission, and the wording that keeps recommendations apart from marks.
