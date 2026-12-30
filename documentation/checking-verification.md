# Three-step answer checking checks (2026-12-30)

One answer book checked by roll number: front page, question paper (reference only), answer pages, then checked and approved marks. Use a test database and samples labelled **SAMPLE FOR TESTING**, never a real student's pages in a shared place. AI checking needs `Ai:ApiKey` on the server; without it every step works up to **Save & Send to AI Checking**, which says why it cannot send.

| # | Do | Expect |
|---|---|---|
| 1 | Sign in as an Exam Admin | GradeX opens on **Check an answer book**: a stepper *1. Front Page (Scan Roll No.)*, *2. Question Paper (Reference Only)*, *3. Answer Pages (Save & Check)* |
| 2 | Step 1: choose a front-page JPG and **Upload and read** | The image beside the values read, as in front-page scanning. Unclear values must be ticked |
| 3 | Clear the subject code and **Confirm and continue** | Refused on the subject code: the answers are checked against the paper of that subject |
| 4 | Enter it again and confirm | *Answer book SUB-… is open for roll number …*. The bar on top shows **Roll No: … \| Subject: …** and stays on every step. The front page is saved and locked |
| 5 | Step 2 with no paper for the subject | *No question paper of … has been uploaded yet*, and an upload box (PDF, JPG or PNG, 20 MB) |
| 6 | Upload the sample question paper | *Being read*, then the questions with their marks and read confidence. Nothing to type |
| 7 | Leave a question read under 85% unticked and **Confirm question paper** | Refused until it is ticked or corrected |
| 8 | Tick or correct, and confirm | *Ready*: questions and total marks, locked. Step 3 opens |
| 9 | Start a second answer book of the same subject and examination | Step 2 is already *Ready* with the same paper |
| 10 | **Replace the question paper**, upload another file | The new paper is read; the old one stays the reference until the new one is confirmed |
| 11 | Step 3: upload the front page among the answer pages | Refused: it looks like a front page |
| 12 | Upload a PDF of inside pages, then two more JPGs | Thumbnails numbered 2, 3, 4…, the new ones after the old |
| 13 | Upload the same PDF again | Refused: already in this answer book |
| 14 | Move a page left or right; remove one | The numbers follow the new order with no gaps |
| 15 | **Save & Send to AI Checking** | A confirmation saying only the inside pages and questions leave the server. Then *Waiting for AI* / *AI checking*, and the page updates by itself. The pages can no longer be changed |
| 16 | When *Marks to check* | **Check the marks** shows the SUB number, never the roll number; a note that the AI marked from the questions only, without an approved key; per question the AI's mark, what it read, why, and a flag where it was unsure |
| 17 | Change a mark without a reason and **Save checked marks** | Refused: say why the mark differs from the AI's |
| 18 | Add the reason, check every question, **Send for approval** | *Waiting for approval*; the marks cannot be changed |
| 19 | As a Super Admin who confirmed the paper or worked on the book, open **Approve checked marks** | The book is listed by SUB number only; *Approve* is not offered: another Super Admin must approve |
| 20 | As another Super Admin: **Send back** for correction | Back to *Marks to check* with the reason in *Decisions* |
| 21 | Send for approval again; the other Super Admin **Approve final marks** | *Approved: … of …*, final and locked |
| 22 | In SQL, try to change a checked mark, an AI mark, the final marks, a page or a question of the ready paper | Refused by the database triggers |

The AI never receives the front page, roll number, name, barcode, serial or SUB number (integration test `An_answer_book_is_checked_by_roll_number_in_three_steps_and_approved_by_a_second_person`). The AI's marks, the checked marks and the decisions are stored in separate tables (PBTE rule 10).
