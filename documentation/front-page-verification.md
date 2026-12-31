# Front-page scanning checks (initial workflow, 2026-12-30)

Exam Admin permissions, account deletion, and scanning a student answer-sheet front page. Use a test database and an image labelled **SAMPLE FOR TESTING**, never a real student's page in a shared place.

| # | Do | Expect |
|---|---|---|
| 1 | Sign in as the Super Admin. **Users → Create user**, role Exam Admin | The account is created with a temporary password |
| 2 | Open the new user | **Modules and operations** shows *Dashboard* (always on), *Answer checking* (view, upload, check marks) and *Front page scanning: view* and *scan* ticked, everything else clear. Approvals, users, roles and permissions are not offered |
| 3 | Sign in as the new Exam Admin (temporary password, authenticator, own password) | GradeX opens on *Check an answer book*. The sidebar has only *Dashboard*, *Answer checking* and *Front page scanning*. The dashboard shows **Operations → Scan Student Answer Sheet – Front Page** |
| 4 | Open `/examinations` by typing the address | *You do not have permission* page; the API answers 403 |
| 5 | **Scan front page**, choose a PDF | Refused before sending: JPG, JPEG or PNG only |
| 6 | Choose a JPG of a front page, check the preview, **Upload and read** | A progress bar, then the review screen: the image beside the values, each marked *Read*, *Unclear* (with confidence) or *Not found* |
| 7 | Look at *Candidate name* | On a front page with a *Candidate's Name* row: the name as written. On the layout without that row: empty, with a note to type it only from an official record |
| 7a | A page whose printed serial is hard to read | The serial is taken from the decoded barcode, marked *Unclear*, with what the printed digits were read as; tick it after checking and save |
| 7b | A page where *Paper (A or B)* is answered by circling a letter | The circled letter is suggested as *Unclear* (80%) |
| 7c | An answer-book page with a header of labelled lines (*Roll No*, *Candidate's Name*, *Technology / Trade*, *Subject*, *Date*, *Paper*) | Each value is read after its label. *Roll number in words*, *Examination*, the signatures and the marks table are *Not found* with "This page has no …": type them if you have them, or leave them empty |
| 7d | A page of a layout GradeX does not know | Nothing is marked *Read*: every value found is *Unclear* at 60% at most, to check or correct |
| 8 | Leave an *Unclear* value as it is and **Confirm and save** | Refused: tick it as checked or correct it |
| 9 | Type a roll number with letters, or a date in the future | The field is marked red with the reason; nothing is saved |
| 10 | Correct the values, tick the unclear ones, **Confirm and save** | *Front page saved as FP-yyyy-nnnnn*. The page shows *Saved*, read-only, with who saved it and when |
| 10a | On the saved page, **Continue to answer checking** | The answer book for its roll number and subject code opens at step 2 (question paper); clicking it again later opens the same answer book |
| 11 | Upload the same image again | Refused: already saved as FP-… |
| 12 | Upload another image with the same barcode, and save | Refused: that barcode is already saved |
| 13 | Upload a page with a roll number and subject code already saved | Refused, with *This is a different examination*; tick it and save again to keep both |
| 14 | On a page in review, **Upload again** | The page is cancelled with the reason and the upload screen opens |
| 15 | **Front pages**: search by roll number, filter *Saved* | Only matching pages; the dashboard figures match |
| 16 | As Super Admin, untick *Front page scanning: scan* for the Exam Admin and save | At once, without signing in again: the Exam Admin's *Scan* button disappears after reload and the API answers 403 |
| 17 | As Super Admin, **Delete** a new Exam Admin who never signed in or worked | The account disappears from the list; the username can be used again |
| 18 | **Delete** the Exam Admin who saved front pages | Refused: they have already worked in GradeX; **Deactivate** is offered instead |
| 19 | As the Exam Admin, call `PUT /api/users/{id}/permissions` or `DELETE /api/users/{id}` | 403 |

The database refuses: an approval or account permission given to an Exam Admin (`CK_UserPermissions_NeverSuperAdminOnly`), changing or deleting a saved front page or its values (`TR_FrontPageScans_Locked`, `TR_FrontPageFieldValues_Locked`), and two saved pages with the same barcode or serial.

Automated: `tests/GradeX.IntegrationTests/FrontPageTests.cs`, `tests/GradeX.UnitTests/FrontPageRulesTests.cs`, `src/app/features/front-pages/front-pages.spec.ts`.
