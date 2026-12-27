# Phase 5 checks (stages 5.1 to 5.3)

Approved subject marks, compilation of candidate results, and validation. Do the [Phase 4 checks](phase-4-verification.md) first, so that at least one answer book has marks approved by a Super Admin.

Results are **provisional**: marks and percentage only. Pass, fail, grades and the result card wait for the official PBTE result rules. Approval, publication and the student portal are later stages.

| # | Do | Expect |
|---|---|---|
| 1 | As an Exam Admin, open **Results → Approved subject marks** and choose the examination | Progress per subject (registered, approved, being evaluated, no answer book) and the approved marks: roll number, candidate, subject, book code, marks, who approved and when |
| 2 | Look for a book whose marks are checked but not yet approved | It is not listed. AI recommendations never appear here |
| 3 | **Results → Result compilation → Compile results**, choose the examination | A new batch `RES-yyyy-nnnnn` opens: candidates, complete, pending and exceptions, and the seven checks with records and failures |
| 4 | Compile the same examination again | Refused: the open batch already covers these candidates |
| 5 | Open a complete candidate | Each subject with its marks, the answer book it came from, and who approved it; total and percentage |
| 6 | A registered candidate without an answer book | *Pending*, and under **Exceptions**: *Missing subject marks* |
| 7 | A subject whose total is larger than its written paper | *Other marks missing*: only the written paper is in GradeX for now |
| 8 | Approve marks for another book, then **Recompile** | The candidate becomes complete; new registrations are added. **Recompile candidate** on an exception rebuilds that one only |
| 9 | **Export CSV** | The file starts with *PROVISIONAL RESULTS, NOT OFFICIAL* |
| 10 | **Discard** with a reason | The batch stays on record, marked discarded, without actions. The examination can be compiled again |
| 11 | Sign in as a student | No Results menu; the API answers 403 |

The database refuses a result for the same registration twice in one batch, marks above the maximum, and a discarded batch without a reason. Deleting an approved mark sheet that a result holds is refused.
