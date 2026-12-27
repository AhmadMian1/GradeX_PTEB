# Phase 3: how to verify

Answer-book scanning, PBTE record verification and booklet assembly. Start both servers as described in the [README](../README.md).

## Before you start

You need an **active** examination from Phase 2 ([Phase 2 checks](phase-2-verification.md)). The sample answer books expect:

| Record | Value |
|---|---|
| Examination | Name `DAE Annual 2026`, active |
| Paper | Paper A of `MATH-113` Applied Mathematics-I, dated 15 June 2026, with an approved version |
| Technology | `CIT` Civil Technology |
| Candidates | Roll numbers `241056` and `241057`, registered for MATH-113 |

As Super Admin, create these accounts under Users:

| Account | Role | Does |
|---|---|---|
| Operator | Exam Admin | Keeps the barcode inventory, creates batches, uploads, checks what was read, settles pages, warnings and critical exceptions |
| Checker | Super Admin (did no work on the book) | Approves answer books |

Nobody can approve an answer book they worked on: uploading, reading it again, typing a barcode, correcting the cover, settling a page or accepting an exception all count. This holds for a Super Admin too.

Sample files are in [samples](samples): the first pages of two answer books, their answer pages mixed in one file, a cover image and a barcode list. (`sample-answer-book.pdf` and `sample-answer-book-anomalies.pdf` are whole books for the older single upload, which is kept in the API only.) They carry no real candidate data and are marked *SAMPLE FOR TESTING*.

## The acceptance workflow

| # | Do this | Expect |
|---|---|---|
| 1 | As the checker: Answer book scanning, **Barcode inventory**. Choose the examination and **Import** [sample-barcode-inventory.csv](samples/sample-barcode-inventory.csv) | Each row's result is shown; the summary card counts the issued serials |
| 2 | **Add range**, for example `500001` to `500010`, width 6. **Void** one of them with a reason | 10 serials added. The voided one shows its reason and can no longer be used |
| 3 | As the operator: **Scanning batches**, **New batch**: the examination, paper A, Civil Technology, a centre and today's date | A draft batch `BTH-2026-00001` with you as the operator. Uploads stay locked until the batch is opened |
| 4 | **Open batch**, then choose a Word file | Refused before upload: only PDF, JPG and PNG up to 50 MB |
| 5 | **Step 1, Scan the first pages**: upload [sample-first-pages.pdf](samples/sample-first-pages.pdf) | A progress bar, then the result. Each page starts one answer book (serials `123456789` and `123456790`); both are read in the background and wait as *Waiting for answer pages* |
| 6 | **Step 2, Scan the answer pages**: upload [sample-answer-pages.pdf](samples/sample-answer-pages.pdf), the inside pages of both books mixed together | The pile is sorted by the barcode on each page: every page joins its book in page-number order. Two pages are listed under *Answer pages without a book*: one carries no barcode, and the barcode of a rescanned sheet could not be read |
| 6a | On each of those two pages: **Put in a book**, choose `123456790`, give a reason. Try **Set aside** without a reason first | Without a reason it is refused. Placed pages join the book and it is read again |
| 6b | Upload `sample-first-pages.pdf` to step 1 again | Refused: the same file (SHA-256) was already uploaded |
| 7 | Open the first book: **Booklet details** | Barcode `123456789`, valid in the inventory. Candidate `241056` found by **roll number**, not by barcode. Pages: 10 received, 5 written, 5 blank |
| 8 | **First page scanner**, cover details | Every value shows the part of the cover it came from and its confidence. Values below 85% are highlighted and must be corrected or ticked as checked |
| 9 | Change a value without a reason, then with a reason; tick the rest; **Save and check records** | Without a reason the save is refused. With one it saves, and the old value, your name and the time are kept in **History** |
| 10 | **Record verification** | Six checks: barcode integrity, candidate, examination, subject, paper, cover data quality. All passed; the book is *Verified, awaiting approval* |
| 11 | **Answer pages** | 10 received, 5 written, 5 blank, 0 flagged, 0 not yet accounted for: "Without page numbers in the booklet, a missing sheet cannot be named" |
| 12 | Open the second book, **Answer pages** | Pages flagged as a possible duplicate, sideways, damaged, faint or already marked, each with the reason it was flagged. The book cannot be verified while any is open |
| 13 | Click each flagged page, look at it full size (rotate if needed), choose what it is (written, blank, duplicate…) with a reason | The counts update; *Not yet accounted for* reaches 0. Every decision is kept in History and cannot be changed later |
| 14 | If a cover value of this book was misread (for example the roll number), correct it on **First page scanner** with a reason | The records are checked again and the candidate `241057` is found |
| 15 | Upload [sample-answer-book-cover.jpg](samples/sample-answer-book-cover.jpg) to **Step 1** of the same batch | A third book with the first book's barcode: a **critical** exception, *the same barcode twice in this batch*. If its barcode cannot be read, type `123456789` under *Enter the serial number* on its **First page scanner** tab |
| 16 | **Exceptions**: filter by severity and type, open the critical one | The operator sees what to do and a link to the place to fix it, but cannot accept a critical exception |
| 17 | As the checker: **Approval**, open the third book, **Reject** with a reason (a second scan of the same book) | Rejected; its exceptions close. A rejected book is never evaluated, and its barcode is free again |
| 18 | As the checker: **Approval**, open the first book | The 12-item checklist is all ticked. **Approve** moves it to *Ready for AI evaluation* (or *Approved, waiting* until the paper's answer key and rubric are approved) |
| 19 | As the operator, open the same book's **Approval** tab | The operator cannot approve: they worked on this book. Neither can the checker approve a book where they accepted an exception |
| 20 | **Ready for AI evaluation** | The approved books are listed with their candidate, paper version and pages. Where the paper's key and rubric were approved later, **Hand over** moves the waiting books |

Then check the records cannot be changed behind the application's back, for example in SQL Server Management Studio:

```sql
UPDATE AnswerBookBarcodes SET Serial = 'X';           -- refused by TR_AnswerBookBarcodes_Immutable
DELETE FROM BookletApprovalRecords;                   -- refused by TR_BookletApprovalRecords_Immutable
```

## Files

| Kind | Rules |
|---|---|
| Step 1 scans | PDF, JPG or PNG, recognized by content, up to 50 MB each and 300 MB a request. Every page is the first page of one book |
| Step 2 scans | The same formats. Into one book: up to 64 pages, added after its pages. As a pile: up to 400 pages of any books of the batch, sorted by the barcode on each page |
| Originals | Stored encrypted and unchanged, with their SHA-256. Every download is audited |
| Barcode list | CSV or Excel with a `Serial` column and an optional `Centre` column, per examination |

```csv
Serial,Centre
123456789,Lahore-01
123456790,Lahore-01
```

## Automated coverage

- **Unit:** cover reading (roll number in figures and words, dates, paper type, technology by code or name), barcode agreement with the printed digits, page classification and the page counts.
- **API** (`ScanningTests`): the workflow above end to end, including the 10 / 5 / 5 / 0 page inventory, a second book with paper B and flagged pages, the critical exception the operator may not accept, separate approval, the ready list and the immutable tables; barcode rules (not in inventory, manual entry, duplicate upload, duplicate in batch, voiding a used serial, another examination's serial, import); batch rules; hand-over once the key and rubric are approved; permissions for each role.
- **API** (`First_pages_and_answer_pages_are_scanned_separately_and_joined_by_barcode`): first pages, a mixed pile uploaded by another person, page order, pages without a book, sorting again after a late first page, setting aside, adding pages to one book, and the pile uploader counting as a maker.
- **Angular:** upload checks, the cover form (reasons, confirmations, who may save), page filters, who may settle an exception, the approval checklist.
