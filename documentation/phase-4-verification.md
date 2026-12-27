# Phase 4 checks

AI evaluation, the automated checks, Physical Examination Control approval and the evaluation report. Do the [Phase 3 checks](phase-3-verification.md) first, so that an approved answer book exists for a paper with an approved answer key and rubric.

You need two accounts: an Exam Admin, who scans, starts AI evaluation, confirms answers and checks the marks, and a Super Admin who did none of that, who approves. You also need the AI key described in the [README](../README.md#turn-on-ai-evaluation). Steps 1 to 4 work without a key.

| # | Do | Expect |
|---|---|---|
| 1 | Open **Papers, keys & rubrics** and a paper | Three tabs side by side: **Question paper**, **Answer key**, **Marking rubric** |
| 2 | Upload a scanned answer book and open it | It opens on **First page scanner**: the scanned first page beside the form filled from it (serial number, roll number, name from the registration, date, technology, subject) |
| 3 | **Answer pages** | Every page in order. Where pages have barcodes, each says whether it belongs to this booklet |
| 4 | Scan a booklet with one sheet from another booklet | The book is held: "Page 4 carries barcode …, not the booklet's …". If the barcodes carry page numbers, missing pages are named |
| 5 | Approve a book as a second person, then open its **AI evaluation** tab | Waiting, then *AI is marking*; the page refreshes itself. Then each question shows the answer as read, its pages, marks and a reason per rubric point, and feedback |
| 5a | If the AI was unsure of an answer or its question, the report says *Answers to check*. Open **Check the answers** | Each piece of writing with its pages, the question chosen, the confidence and the status. Unsure words are dotted. Page 1 is never shown |
| 5b | **Decide** on one: confirm a question, correct the text, give a reason | Saved and listed under *History*; the AI's original reading stays beside the correction |
| 5c | **Send for AI marking** | Only confirmed answers are marked. Afterwards nothing on this screen can be changed |
| 5d | As Super Admin, **AI evaluation → Settings** | Change the threshold (50–99%) or turn off confirming by itself. An Exam Admin has no Settings button |
| 6 | **AI evaluation** in the menu | Counts for each stage, search and filters. *Evaluate waiting books* sends books that have not been evaluated |
| 7 | Evaluate a book with a page held back or an answer marked unreadable | Stage *Needs correction*; the report lists the problems. **Accept and send for approval** needs a reason, or evaluate again after correcting |
| 8 | As the Physical Control Exam Admin, open **Physical Control approval** | Books waiting for approval, by code only: no name, roll number or serial number |
| 9 | Open one as someone who scanned it or sent it to the AI | Approve and Send back are missing, with the reason: someone else must approve its marks |
| 10 | As the Physical Control Exam Admin, choose **Accept AI mark and go on** | The mark is saved and the next question opens on the page of its answer |
| 11 | Change a mark without a reason | Refused: "Say why the mark differs from the recommended …" |
| 12 | As the Exam Admin, check every question. Then, as the Super Admin, **Approve marks** | The Exam Admin sees no approve button. The button works only once every question has a mark. The marks are final; nothing can be changed |
| 13 | On another book, as the Super Admin, **Send back** with a reason | Stage *Returned*; the report shows who sent it back and why. Evaluate it again: it comes back to *Awaiting approval* with the rejection still shown |
| 14 | As the Exam Admin, open the report and **Print report** | Identity, pages, every question with the approved mark and the AI's, total and pass or fail. It says *Provisional* |

The database refuses changes behind the application's back:

```sql
UPDATE MarkRecommendations SET RecommendedMarks = 10;   -- refused by TR_MarkRecommendations_Immutable
UPDATE ExaminerMarks SET Marks = 10;                    -- refused once the marks are approved or rejected
UPDATE ReadAnswers SET Transcript = 'x';                 -- refused by TR_ReadAnswers_KeepOriginal
DELETE FROM ReadAnswerChanges;                           -- refused by TR_ReadAnswerChanges_Immutable
```

## Judge the AI before relying on it

The automated tests use a stand-in for the AI service, so they prove the workflow, not the quality of the marks. Before real use, have experienced examiners mark a set of real answer books without seeing the recommendations, then compare. Include poor handwriting, Urdu answers and diagrams.

## Automated coverage

- **Unit** (`EvaluationTests`, `PageBarcodeTests`): the two requests and their answers, refusals and errors of the service, marks kept within the rubric, the best-of rule, covering barcodes, matching pages to their booklet, missing and repeated page numbers.
- **API** (`EvaluationTests`): hand-over to report, checking answers as read and sending them for marking, the threshold setting (Super Admin only), retrying a busy service, what is sent to the AI (no identity), failures and retries, the automated checks and accepting them, approval and rejection by Physical Control, who may not decide, locking, permissions, replaced keys and rubrics. `AdministrationTests`: the two staff roles; every Exam Admin does all the work and no approval can be given to their role. `EvaluationTests`: an Exam Admin checks, cannot approve; a Super Admin who gave a mark cannot approve; another one approves.
- **Angular** (`evaluation.spec.ts`): accepting and changing marks, the order of questions, approving and sending back, the reason a maker may not decide, and the wording that keeps recommendations apart from marks.
