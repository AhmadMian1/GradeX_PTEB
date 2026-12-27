using System.Globalization;
using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Scanning;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Scanning;

/// <summary>One comparison made by the record checks.</summary>
public sealed record VerificationFinding(string Check, string Item, string? Expected, string? Found, CheckResult Result, string Message);

/// <summary>A problem found by the checks. Key: type, field and page.</summary>
public sealed record Problem(ExceptionType Type, ExceptionSeverity Severity, string Description, CoverField? Field = null,
    string? Expected = null, string? Found = null, int? PageId = null);

/// <summary>
/// Checks a book against the PBTE records, keeps its exceptions in step with what the checks find, and works out its
/// status. Run after processing and after every correction. The barcode is used only to identify the physical book;
/// the candidate is found by roll number in the examination's registrations.
/// </summary>
public sealed class BookletVerifier(IApplicationDbContext db, TimeProvider clock)
{
    public const string BarcodeCheck = "Barcode integrity", CandidateCheck = "Candidate match", ExaminationCheck = "Examination match",
        SubjectCheck = "Subject match", PaperCheck = "Paper match", QualityCheck = "Cover data quality";

    /// <summary>Fields a book cannot be verified without.</summary>
    public static readonly CoverField[] RequiredFields =
    [
        CoverField.RollNumber, CoverField.ExaminationName, CoverField.ExamDate, CoverField.SubjectName, CoverField.SubjectCode,
        CoverField.Technology, CoverField.PaperType
    ];

    /// <summary>Problems an authorized person may accept with a reason. The rest must be corrected or the book rejected.</summary>
    public static readonly ExceptionType[] Acceptable =
    [
        ExceptionType.ExaminationMismatch, ExceptionType.DateMismatch, ExceptionType.SubjectMismatch, ExceptionType.SubjectCodeMismatch,
        ExceptionType.TechnologyMismatch, ExceptionType.PaperMismatch, ExceptionType.MissingSignature, ExceptionType.MarksAlreadyEntered,
        ExceptionType.PageOrder, ExceptionType.IncompleteBooklet, ExceptionType.PageFromOtherBook, ExceptionType.PageBarcodeUnreadable
    ];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Loads a book with everything the checks and screens need, tracked for changes.</summary>
    public async Task<AnswerBook> LoadAsync(int id, CancellationToken ct)
    {
        var book = await db.AnswerBooks
            .Include(b => b.Batch).ThenInclude(x => x.Examination)
            .Include(b => b.Batch).ThenInclude(x => x.Technology)
            .Include(b => b.Paper).ThenInclude(p => p.Subject)
            .FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new NotFoundException("Answer book");
        // Loaded one collection at a time; tracking fills the navigation properties.
        await db.AnswerBookPages.Where(p => p.AnswerBookId == id).LoadAsync(ct);
        await db.CoverFields.Where(f => f.AnswerBookId == id).LoadAsync(ct);
        await db.BookletExceptions.Where(e => e.AnswerBookId == id).LoadAsync(ct);
        await db.ScannedFiles.Where(f => f.AnswerBookId == id).LoadAsync(ct);
        return book;
    }

    /// <summary>Checks the barcode against the inventory and links the book to it when it is valid.</summary>
    public async Task<BarcodeValidation> ValidateBarcodeAsync(AnswerBook book, string? serial, CancellationToken ct)
    {
        serial = NormalizeSerial(serial);
        book.BarcodeSerial = serial;
        book.BarcodeInventoryId = null;
        var result = BarcodeValidation.Unreadable;
        if (serial is not null)
        {
            var item = await db.BarcodeInventory.AsNoTracking().FirstOrDefaultAsync(i => i.Serial == serial, ct);
            if (item is null) result = BarcodeValidation.NotInInventory;
            else if (item.ExaminationId != book.ExaminationId) result = BarcodeValidation.OtherExamination;
            else if (item.Status == BarcodeInventoryStatus.Voided) result = BarcodeValidation.Voided;
            else
            {
                var other = await db.AnswerBooks.AsNoTracking().Where(b => b.Id != book.Id && b.Status != AnswerBookStatus.Rejected
                    && (b.BarcodeInventoryId == item.Id || b.BarcodeSerial == serial)).Select(b => new { b.BatchId }).FirstOrDefaultAsync(ct);
                result = other is null ? BarcodeValidation.Valid : other.BatchId == book.BatchId ? BarcodeValidation.DuplicateInBatch : BarcodeValidation.AlreadyUsed;
                if (result == BarcodeValidation.Valid) book.BarcodeInventoryId = item.Id;
            }
        }
        book.BarcodeValidation = result;
        return result;
    }

    public static string? NormalizeSerial(string? serial)
    {
        var clean = string.Concat((serial ?? "").Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        return clean.Length == 0 ? null : clean;
    }

    /// <summary>
    /// Runs the six checks, records them, opens and closes exceptions, recounts the pages and sets the status. A book
    /// with a critical failure is held and can never move on by itself.
    /// </summary>
    public async Task<BookletVerificationRecord> VerifyAsync(AnswerBook book, int? requestedBy, CancellationToken ct)
    {
        var findings = new List<VerificationFinding>();
        var problems = new List<Problem>();
        var accepted = book.Exceptions.Where(e => e.Resolution == ExceptionResolution.Accepted).ToList();
        var fields = Enum.GetValues<CoverField>().ToDictionary(f => f, f => book.CoverFields.FirstOrDefault(x => x.Field == f));

        // A finding that a person already accepted for the same value counts as passed.
        CheckResult Add(string check, string item, string? expected, string? found, CheckResult result, string message, Problem? problem = null)
        {
            if (problem is not null && result != CheckResult.Passed)
            {
                var acceptance = accepted.LastOrDefault(a => a.Type == problem.Type && a.Field == problem.Field && a.PageId == problem.PageId && a.Found == problem.Found);
                if (acceptance is not null) (result, message) = (CheckResult.Passed, $"Accepted by an authorized person: {acceptance.ResolutionNote}");
                else problems.Add(problem);
            }
            findings.Add(new VerificationFinding(check, item, expected, found, result, message));
            return result;
        }
        // A value a person has not confirmed and that was read with low confidence cannot be relied on.
        string? Trusted(CoverField field, string check, string label)
        {
            var value = fields[field];
            if (value?.Value is null)
            {
                Add(check, label, null, null, CheckResult.ManualReview, $"{label} is not on the cover or could not be read. Enter it from the answer book.",
                    new Problem(ExceptionType.MissingCoverField, ExceptionSeverity.Warning, $"{label} is missing. Enter it from the physical answer book.", field));
                return null;
            }
            if (value.NeedsReview)
            {
                Add(check, label, null, value.Value, CheckResult.ManualReview, $"{label} was read with {Percent(value.Confidence)} confidence. Compare it with the cover and confirm it.",
                    new Problem(ExceptionType.LowConfidence, ExceptionSeverity.Warning, $"{label} was read as \"{value.Value}\" with {Percent(value.Confidence)} confidence.", field, Found: value.Value));
                return null;
            }
            return value.Value;
        }

        // A. Barcode integrity: the barcode only identifies the physical book.
        var barcode = book.BarcodeValidation ?? BarcodeValidation.Unreadable;
        var barcodeField = fields[CoverField.BarcodeSerial];
        var barcodeResult = barcode switch
        {
            BarcodeValidation.Valid when barcodeField is { NeedsReview: true } => Add(BarcodeCheck, "Barcode", null, book.BarcodeSerial, CheckResult.ManualReview,
                $"The barcode was read with {Percent(barcodeField.Confidence)} confidence. Compare it with the book and confirm it.",
                new Problem(ExceptionType.LowConfidence, ExceptionSeverity.Warning, $"The barcode was read as {book.BarcodeSerial} with {Percent(barcodeField.Confidence)} confidence.", CoverField.BarcodeSerial, Found: book.BarcodeSerial)),
            BarcodeValidation.Valid => Add(BarcodeCheck, "Barcode", "In the inventory of this examination, used once", book.BarcodeSerial, CheckResult.Passed,
                "The serial number is in the inventory of this examination and no other book uses it."),
            BarcodeValidation.Unreadable => Add(BarcodeCheck, "Barcode", null, null, CheckResult.ManualReview, "No barcode could be read. Type the serial number printed on the book.",
                new Problem(ExceptionType.BarcodeUnreadable, ExceptionSeverity.Warning, "The barcode could not be read. Enter the serial number by hand.")),
            _ => Add(BarcodeCheck, "Barcode", "In the inventory of this examination, used once", book.BarcodeSerial, CheckResult.Failed, BarcodeMessage(barcode, book.BarcodeSerial),
                new Problem(BarcodeException(barcode), ExceptionSeverity.Critical, BarcodeMessage(barcode, book.BarcodeSerial), CoverField.BarcodeSerial, Found: book.BarcodeSerial))
        };

        // B. Candidate: by roll number in this examination's registrations.
        var paper = book.Paper;
        var examination = book.Batch.Examination;
        book.RegistrationId = book.CandidateId = book.RegistrationSubjectId = null;
        var candidateResults = new List<CheckResult>();
        var subjectResults = new List<CheckResult>();
        ExamRegistration? registration = null;
        book.RollNumber = Truncate(fields[CoverField.RollNumber]?.Value?.Trim().ToUpperInvariant(), 20);
        var roll = Trusted(CoverField.RollNumber, CandidateCheck, "Roll number");
        if (roll is not null)
        {
            roll = book.RollNumber!;
            registration = await db.ExamRegistrations.AsNoTracking().Include(r => r.Candidate).Include(r => r.Technology)
                .Include(r => r.Subjects).ThenInclude(s => s.ExaminationSubject)
                .FirstOrDefaultAsync(r => r.ExaminationId == book.ExaminationId && r.RollNumber == roll, ct);
            if (registration is null)
                candidateResults.Add(Add(CandidateCheck, "Roll number", "Registered in " + examination.Code, roll, CheckResult.Failed,
                    $"No candidate has roll number {roll} in {examination.Code}.",
                    new Problem(ExceptionType.RollNumberNotFound, ExceptionSeverity.Critical, $"No candidate has roll number {roll} in {examination.Code}.", CoverField.RollNumber, Found: roll)));
            else if (registration.Status == RegistrationStatus.Cancelled)
                candidateResults.Add(Add(CandidateCheck, "Registration", "Registered", "Cancelled", CheckResult.Failed,
                    $"The registration of roll number {roll} is cancelled.",
                    new Problem(ExceptionType.RegistrationCancelled, ExceptionSeverity.Critical, $"The registration of roll number {roll} ({registration.Candidate.RegistrationNumber}) is cancelled.", CoverField.RollNumber, Found: roll)));
            else
            {
                candidateResults.Add(Add(CandidateCheck, "Roll number", roll, roll, CheckResult.Passed,
                    $"Registered: {registration.Candidate.FullName}, registration number {registration.Candidate.RegistrationNumber}."));
                (book.RegistrationId, book.CandidateId) = (registration.Id, registration.CandidateId);
                var subject = registration.Subjects.FirstOrDefault(s => s.ExaminationSubject.SubjectId == paper.SubjectId);
                if (subject is null)
                    subjectResults.Add(Add(SubjectCheck, "Registered subject", paper.Subject.Code, null, CheckResult.Failed,
                        $"Roll number {roll} is not registered for {paper.Subject.Code} {paper.Subject.Name}.",
                        new Problem(ExceptionType.NotRegisteredForSubject, ExceptionSeverity.Critical, $"Roll number {roll} is not registered for {paper.Subject.Code}.", Found: roll)));
                else if (await db.AnswerBooks.AsNoTracking().Where(b => b.Id != book.Id && b.Status != AnswerBookStatus.Rejected && b.RegistrationSubjectId == subject.Id)
                             .Select(b => b.Code).FirstOrDefaultAsync(ct) is { } other)
                    candidateResults.Add(Add(CandidateCheck, "One book per subject", "No other book", other, CheckResult.Failed,
                        $"Answer book {other} is already linked to roll number {roll} for this paper.",
                        new Problem(ExceptionType.DuplicateCandidateBook, ExceptionSeverity.Critical, $"Answer book {other} is already linked to roll number {roll} for this paper.", Found: other)));
                else
                {
                    book.RegistrationSubjectId = subject.Id;
                    subjectResults.Add(Add(SubjectCheck, "Registered subject", paper.Subject.Code, paper.Subject.Code, CheckResult.Passed, $"Registered for {paper.Subject.Code}."));
                }
            }
            // The roll number in words must say the same as the figures.
            if (fields[CoverField.RollNumberInWords] is { Value: { } words } && ToDigits(words) is { } spoken && spoken != roll && !fields[CoverField.RollNumberInWords]!.IsConfirmed)
                candidateResults.Add(Add(CandidateCheck, "Roll number in words", roll, words, CheckResult.ManualReview,
                    $"The roll number in words reads as {spoken}. Check both on the cover.",
                    new Problem(ExceptionType.LowConfidence, ExceptionSeverity.Warning, $"The roll number in words reads as {spoken}, the figures as {roll}.", CoverField.RollNumberInWords, Found: words)));
        }
        else candidateResults.Add(CheckResult.ManualReview);

        var technology = Trusted(CoverField.Technology, CandidateCheck, "Technology");
        if (technology is not null)
        {
            var expected = registration?.Technology ?? book.Batch.Technology;
            if (expected is not null)
                candidateResults.Add(TextMatch.SameTechnology(expected.Code, expected.Name, technology)
                    ? Add(CandidateCheck, "Technology", expected.Name, technology, CheckResult.Passed, "Matches the candidate's technology.")
                    : Add(CandidateCheck, "Technology", expected.Name, technology, CheckResult.Failed, $"The cover says {technology}; the registration says {expected.Name}.",
                        new Problem(ExceptionType.TechnologyMismatch, ExceptionSeverity.Critical, $"The cover says {technology}; the record says {expected.Name}.", CoverField.Technology, expected.Name, technology)));
        }
        else candidateResults.Add(CheckResult.ManualReview);
        if (registration is not null && book.Batch.Technology is { } batchTechnology && registration.TechnologyId != batchTechnology.Id)
            candidateResults.Add(Add(CandidateCheck, "Batch technology", batchTechnology.Name, registration.Technology.Name, CheckResult.Failed,
                $"This batch is for {batchTechnology.Name}, but the candidate is registered for {registration.Technology.Name}.",
                new Problem(ExceptionType.TechnologyMismatch, ExceptionSeverity.Critical, $"The batch is for {batchTechnology.Name}; the candidate is registered for {registration.Technology.Name}.",
                    Expected: batchTechnology.Name, Found: registration.Technology.Name)));

        // Examination name and date.
        var examinationResults = new List<CheckResult>();
        if (Trusted(CoverField.ExaminationName, ExaminationCheck, "Examination name") is { } name)
        {
            var score = Math.Max(TextMatch.Similarity(examination.Name, name), TextMatch.Same(examination.Code, name) ? 1 : 0);
            examinationResults.Add(score >= 0.75 ? Add(ExaminationCheck, "Examination", examination.Name, name, CheckResult.Passed, "Matches the examination of this batch.")
                : Add(ExaminationCheck, "Examination", examination.Name, name, score >= 0.4 ? CheckResult.ManualReview : CheckResult.Failed,
                    $"The cover says \"{name}\"; this batch is for {examination.Name}.",
                    new Problem(ExceptionType.ExaminationMismatch, score >= 0.4 ? ExceptionSeverity.Warning : ExceptionSeverity.Critical,
                        $"The cover says \"{name}\"; the batch is for {examination.Name}.", CoverField.ExaminationName, examination.Name, name)));
        }
        else examinationResults.Add(CheckResult.ManualReview);
        if (Trusted(CoverField.ExamDate, ExaminationCheck, "Date") is { } dateText)
        {
            var expected = paper.ExamDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var date = DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateOnly?)null;
            var matches = date is not null && (paper.ExamDate is { } paperDate ? date == paperDate : date >= examination.StartDate && date <= examination.EndDate);
            examinationResults.Add(matches ? Add(ExaminationCheck, "Date", expected ?? "During the examination", dateText, CheckResult.Passed, "Matches the date of the paper.")
                : Add(ExaminationCheck, "Date", expected ?? $"{examination.StartDate:yyyy-MM-dd} to {examination.EndDate:yyyy-MM-dd}", dateText, CheckResult.Failed,
                    date is null ? $"\"{dateText}\" is not a date." : $"The cover date {dateText} is not the date of this paper.",
                    new Problem(ExceptionType.DateMismatch, ExceptionSeverity.Critical, $"The cover date {dateText} does not match the paper ({expected ?? "no date set"}).", CoverField.ExamDate, expected, dateText)));
        }
        else examinationResults.Add(CheckResult.ManualReview);

        // Subject name and code.
        if (Trusted(CoverField.SubjectCode, SubjectCheck, "Subject code") is { } code)
            subjectResults.Add(TextMatch.Same(paper.Subject.Code, code) ? Add(SubjectCheck, "Subject code", paper.Subject.Code, code, CheckResult.Passed, "Matches the paper of this batch.")
                : Add(SubjectCheck, "Subject code", paper.Subject.Code, code, CheckResult.Failed, $"The cover says {code}; this batch is for {paper.Subject.Code}.",
                    new Problem(ExceptionType.SubjectCodeMismatch, ExceptionSeverity.Critical, $"The cover says {code}; the batch is for {paper.Subject.Code}.", CoverField.SubjectCode, paper.Subject.Code, code)));
        else subjectResults.Add(CheckResult.ManualReview);
        if (Trusted(CoverField.SubjectName, SubjectCheck, "Subject name") is { } subjectName)
        {
            var score = TextMatch.Similarity(paper.Subject.Name, subjectName);
            subjectResults.Add(score >= 0.75 ? Add(SubjectCheck, "Subject name", paper.Subject.Name, subjectName, CheckResult.Passed, "Matches the paper of this batch.")
                : Add(SubjectCheck, "Subject name", paper.Subject.Name, subjectName, score >= 0.4 ? CheckResult.ManualReview : CheckResult.Failed,
                    $"The cover says \"{subjectName}\"; this batch is for {paper.Subject.Name}.",
                    new Problem(ExceptionType.SubjectMismatch, score >= 0.4 ? ExceptionSeverity.Warning : ExceptionSeverity.Critical,
                        $"The cover says \"{subjectName}\"; the batch is for {paper.Subject.Name}.", CoverField.SubjectName, paper.Subject.Name, subjectName)));
        }
        else subjectResults.Add(CheckResult.ManualReview);

        // Paper type and its approved version.
        var paperResults = new List<CheckResult>();
        if (Trusted(CoverField.PaperType, PaperCheck, "Paper") is { } type)
            paperResults.Add(TextMatch.Same(paper.PaperType, type) ? Add(PaperCheck, "Paper", paper.PaperType, type, CheckResult.Passed, "Matches the paper of this batch.")
                : Add(PaperCheck, "Paper", paper.PaperType, type, CheckResult.Failed, $"The cover says paper {type}; this batch is for paper {paper.PaperType}.",
                    new Problem(ExceptionType.PaperMismatch, ExceptionSeverity.Critical, $"The cover says paper {type}; the batch is for paper {paper.PaperType}.", CoverField.PaperType, paper.PaperType, type)));
        else paperResults.Add(CheckResult.ManualReview);
        book.PaperVersionId = await db.PaperVersions.Where(v => v.PaperId == paper.Id && v.Status == DocumentStatus.Approved).Select(v => (int?)v.Id).FirstOrDefaultAsync(ct);
        paperResults.Add(book.PaperVersionId is null
            ? Add(PaperCheck, "Approved version", "Approved", "None", CheckResult.Failed, $"{paper.Title} has no approved version, so its books cannot be evaluated.")
            : Add(PaperCheck, "Approved version", "Approved", "Approved", CheckResult.Passed, $"Linked to the approved version of {paper.Title}."));

        // C. Data quality: what the checks above did not already cover.
        var qualityResults = new List<CheckResult>();
        foreach (var field in RequiredFields)
            qualityResults.Add(fields[field] is { Value: not null, NeedsReview: false } ? CheckResult.Passed : CheckResult.ManualReview);
        foreach (var (field, label) in new[] { (CoverField.CandidateSignature, "Candidate's signature"), (CoverField.SuperintendentSignature, "Superintendent's signature") })
            if (fields[field]?.Value is "Not found")
                qualityResults.Add(Add(QualityCheck, label, "Present", "Not found", CheckResult.ManualReview, $"{label} space looks empty. Check the cover.",
                    new Problem(ExceptionType.MissingSignature, ExceptionSeverity.Warning, $"{label} space looks empty.", field, "Present", "Not found")));
        if (fields[CoverField.MarksTable]?.Value is "Has entries")
            qualityResults.Add(Add(QualityCheck, "Marks table", "Blank", "Has entries", CheckResult.ManualReview, "Something is written in the marks table before evaluation.",
                new Problem(ExceptionType.MarksAlreadyEntered, ExceptionSeverity.Warning, "Something is written in the marks table before evaluation.", CoverField.MarksTable, "Blank", "Has entries")));
        var unsure = fields.Values.OfType<CoverFieldValue>().Count(f => RequiredFields.Contains(f.Field) && f.NeedsReview);
        findings.Add(new VerificationFinding(QualityCheck, "Required fields", "Read reliably or confirmed", unsure == 0 ? "All" : $"{unsure} need review",
            unsure == 0 ? CheckResult.Passed : CheckResult.ManualReview, unsure == 0 ? "Every required field was read reliably or confirmed by a person."
                : $"{unsure} required fields were read with less than {CoverFieldValue.ReliableConfidence:P0} confidence or are missing."));

        // Pages: every page must be accounted for.
        foreach (var page in book.Pages.Where(p => !p.IsAccountedFor).OrderBy(p => p.ScanSequence))
            problems.Add(new Problem(PageException(page.Classification), ExceptionSeverity.Warning,
                $"Page {page.ScanSequence} is {Describe(page.Classification)}{(page.Note is null ? "." : ": " + page.Note)}", PageId: page.Id));
        var sequence = PageBarcodes.Check(book);
        foreach (var problem in PageBarcodes.Problems(book, sequence))
            if (!accepted.Any(a => a.Type == problem.Type && a.PageId == problem.PageId && a.Found == problem.Found)) problems.Add(problem);
        Recount(book);
        var cover = book.Pages.FirstOrDefault(p => p.IsCover);
        if (book.Pages.Count > 0 && cover?.ScanSequence != 1)
        {
            var problem = new Problem(ExceptionType.PageOrder, ExceptionSeverity.Warning, cover is null
                ? "No page looks like the cover, so the scanning order cannot be checked." : $"The cover is page {cover.ScanSequence}, not page 1: the pages may be out of order.",
                Found: cover?.ScanSequence.ToString(CultureInfo.InvariantCulture));
            if (!accepted.Any(a => a.Type == problem.Type && a.Found == problem.Found)) problems.Add(problem);
        }
        if (book.InventoryStatus == InventoryStatus.ConfirmedMissing)
            problems.Add(new Problem(ExceptionType.IncompleteBooklet, ExceptionSeverity.Critical, $"Pages are recorded as missing: {book.InventoryNote}", Found: "ConfirmedMissing"));
        else if (book.InventoryStatus == InventoryStatus.SuspectedIncomplete && !accepted.Any(a => a.Type == ExceptionType.IncompleteBooklet && a.Found == "SuspectedIncomplete"))
            problems.Add(new Problem(ExceptionType.IncompleteBooklet, ExceptionSeverity.Warning, book.InventoryNote ?? "Fewer pages were received than this answer book has.", Found: "SuspectedIncomplete"));
        if (book.ProcessedAt is null && book.Exceptions.FirstOrDefault(e => e.Type == ExceptionType.ProcessingFailed && e.Status == ExceptionStatus.Open) is { } failed)
            problems.Add(new Problem(ExceptionType.ProcessingFailed, failed.Severity, failed.Description));

        var record = new BookletVerificationRecord
        {
            AnswerBookId = book.Id, BarcodeIntegrity = barcodeResult, CandidateMatch = Combine(candidateResults), ExaminationMatch = Combine(examinationResults),
            SubjectMatch = Combine(subjectResults), PaperMatch = Combine(paperResults), CoverDataQuality = Combine(qualityResults),
            Findings = Truncate(JsonSerializer.Serialize(findings, JsonSerializerOptions.Web), 8000), RequestedBy = requestedBy, VerifiedAt = Now
        };
        record.Outcome = Combine([record.BarcodeIntegrity, record.CandidateMatch, record.ExaminationMatch, record.SubjectMatch, record.PaperMatch, record.CoverDataQuality]);
        book.Verifications.Add(record);
        Sync(book, problems, requestedBy);
        SetStatus(book, record);
        return record;
    }

    /// <summary>Opens exceptions for new problems and closes those no longer found.</summary>
    private void Sync(AnswerBook book, List<Problem> problems, int? userId)
    {
        static bool SameKey(BookletException e, Problem p) => e.Type == p.Type && e.Field == p.Field && e.PageId == p.PageId;
        // A request from the approver stays open until a person settles it.
        foreach (var open in book.Exceptions.Where(e => e.Status == ExceptionStatus.Open && e.Type != ExceptionType.ReturnedByApprover && !problems.Any(p => SameKey(e, p) && p.Found == e.Found)).ToList())
            (open.Status, open.Resolution, open.ResolvedAt, open.ResolvedBy, open.ResolutionNote) =
                (ExceptionStatus.Resolved, ExceptionResolution.Corrected, Now, userId, "No longer found when the book was checked again.");
        foreach (var problem in problems.DistinctBy(p => (p.Type, p.Field, p.PageId)))
        {
            var open = book.Exceptions.FirstOrDefault(e => e.Status == ExceptionStatus.Open && SameKey(e, problem));
            if (open is not null)
            {
                (open.Description, open.Severity, open.Expected, open.Found) = (Truncate(problem.Description, 500), problem.Severity, problem.Expected, problem.Found);
                continue;
            }
            book.Exceptions.Add(new BookletException
            {
                Type = problem.Type, Severity = problem.Severity, Status = ExceptionStatus.Open, Field = problem.Field, PageId = problem.PageId,
                Description = Truncate(problem.Description, 500), Expected = Truncate(problem.Expected, 300), Found = Truncate(problem.Found, 300), RaisedAt = Now
            });
        }
    }

    /// <summary>Counts pages by what they are. A page is accounted for once it is written, blank, or settled by a person.</summary>
    public static void Recount(AnswerBook book)
    {
        book.PageCount = book.Pages.Count;
        book.WrittenPages = book.Pages.Count(p => p.Classification == PageClassification.Written);
        book.BlankPages = book.Pages.Count(p => p.Classification == PageClassification.Blank);
        book.UnaccountedPages = book.Pages.Count(p => !p.IsAccountedFor);
        // Pages settled as unreadable, damaged or duplicate are counted as written: they hold the candidate's work.
        book.WrittenPages += book.Pages.Count(p => p.IsAccountedFor && p.Classification is not (PageClassification.Written or PageClassification.Blank));
        if (book.InventoryStatus is InventoryStatus.ConfirmedMissing or InventoryStatus.SuspectedIncomplete) return;
        var sequence = PageBarcodes.Sequence(book);
        if (book.UnaccountedPages == 0 && sequence is { First: { } first, Last: { } last })
        {
            (book.InventoryStatus, book.InventoryNote) = sequence.Missing.Count > 0
                ? (InventoryStatus.Uncertain, $"The page barcodes show that {PageBarcodes.Describe(sequence.Missing)} missing between pages {first} and {last}.")
                : (InventoryStatus.Complete, $"All {book.PageCount} pages received are accounted for. The page barcodes run from {first} to {last} without a gap.");
            return;
        }
        var orderKnown = book.Pages.FirstOrDefault(p => p.IsCover)?.ScanSequence == 1;
        (book.InventoryStatus, book.InventoryNote) = book.UnaccountedPages > 0 || !orderKnown
            ? (InventoryStatus.Uncertain, book.UnaccountedPages > 0 ? $"{book.UnaccountedPages} pages still need review." : "The cover is not the first page scanned.")
            : (InventoryStatus.Complete, $"All {book.PageCount} pages received are accounted for. Without page numbers in the booklet, a missing sheet cannot be named.");
    }

    /// <summary>The status follows from what is still open, in the order the work is done.</summary>
    private static void SetStatus(AnswerBook book, BookletVerificationRecord record)
    {
        if (book.IsFinal) return;
        var open = book.Exceptions.Where(e => e.Status == ExceptionStatus.Open).ToList();
        var coverPending = RequiredFields.Any(f => book.CoverFields.FirstOrDefault(x => x.Field == f) is not { Value: not null, NeedsReview: false });
        (book.Status, book.StatusReason) = true switch
        {
            _ when open.FirstOrDefault(e => e.Severity == ExceptionSeverity.Critical) is { } critical => (AnswerBookStatus.Exception, critical.Description),
            _ when record.BarcodeIntegrity != CheckResult.Passed => (AnswerBookStatus.BarcodeVerificationPending, "The barcode must be read or entered and confirmed."),
            _ when coverPending => (AnswerBookStatus.CoverVerificationPending, "Some cover details need to be checked against the cover."),
            _ when record.CandidateMatch != CheckResult.Passed || record.ExaminationMatch != CheckResult.Passed || record.SubjectMatch != CheckResult.Passed
                || record.PaperMatch != CheckResult.Passed => (AnswerBookStatus.CandidateVerificationPending, "The candidate and examination details need checking."),
            _ when book.AwaitsAnswerPages => (AnswerBookStatus.AwaitingAnswerPages, "First page read. Scan the answer pages of this book next (step 2)."),
            _ when book.UnaccountedPages > 0 => (AnswerBookStatus.PageVerificationPending, $"{book.UnaccountedPages} pages need review."),
            _ when open.Count > 0 => (AnswerBookStatus.ManualReview, open[0].Description),
            _ when record.Outcome != CheckResult.Passed => (AnswerBookStatus.ManualReview, "Some checks still need a person."),
            _ => (AnswerBookStatus.Verified, "All checks passed. Waiting for approval by someone who did not work on this book.")
        };
        book.StatusReason = Truncate(book.StatusReason, 500);
        if (book.Status == AnswerBookStatus.Verified) book.VerifiedAt ??= record.VerifiedAt;
        else book.VerifiedAt = null;
    }

    private static CheckResult Combine(IEnumerable<CheckResult> results)
    {
        var all = results.ToList();
        return all.Contains(CheckResult.Failed) ? CheckResult.Failed : all.Contains(CheckResult.ManualReview) || all.Count == 0 ? CheckResult.ManualReview : CheckResult.Passed;
    }

    private static ExceptionType BarcodeException(BarcodeValidation validation) => validation switch
    {
        BarcodeValidation.NotInInventory => ExceptionType.BarcodeNotInInventory,
        BarcodeValidation.OtherExamination => ExceptionType.BarcodeOtherExamination,
        BarcodeValidation.Voided => ExceptionType.BarcodeVoided,
        BarcodeValidation.AlreadyUsed => ExceptionType.BarcodeAlreadyUsed,
        BarcodeValidation.DuplicateInBatch => ExceptionType.BarcodeDuplicateInBatch,
        _ => ExceptionType.BarcodeUnreadable
    };

    public static string BarcodeMessage(BarcodeValidation validation, string? serial) => validation switch
    {
        BarcodeValidation.Valid => $"{serial} is valid for this examination.",
        BarcodeValidation.NotInInventory => $"{serial} is not in the barcode inventory. Check the number, or ask an Exam Admin whether it was issued.",
        BarcodeValidation.OtherExamination => $"{serial} was issued for another examination.",
        BarcodeValidation.Voided => $"{serial} was voided in the inventory.",
        BarcodeValidation.AlreadyUsed => $"{serial} already belongs to another answer book.",
        BarcodeValidation.DuplicateInBatch => $"{serial} appears twice in this batch: the same book may have been scanned twice.",
        _ => "No barcode could be read."
    };

    private static ExceptionType PageException(PageClassification classification) => classification switch
    {
        PageClassification.SuspectedDuplicate => ExceptionType.DuplicatePage,
        PageClassification.Damaged => ExceptionType.DamagedPage,
        PageClassification.Unreadable => ExceptionType.UnreadablePage,
        PageClassification.Rotated => ExceptionType.RotatedPage,
        _ => ExceptionType.UncertainPage
    };

    public static string Describe(PageClassification classification) => classification switch
    {
        PageClassification.SuspectedDuplicate => "a suspected duplicate",
        PageClassification.Uncertain => "uncertain: it may be blank or written",
        _ => classification.ToString().ToLowerInvariant()
    };

    private static string? ToDigits(string words)
    {
        var digits = string.Concat(words.Where(char.IsDigit));
        return digits.Length > 0 ? digits : NumberWords.ToDigits(words);
    }

    private static string Percent(decimal? confidence) => confidence is null ? "no" : confidence.Value.ToString("P0", CultureInfo.InvariantCulture);

    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(text))]
    private static string? Truncate(string? text, int max) => text is null ? null : text.Length > max ? text[..max] : text;
}

/// <summary>Compares names written by hand with official names.</summary>
public static class TextMatch
{
    public static bool Same(string a, string b) => string.Equals(Plain(a), Plain(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 0 to 1: how much of the official name the written one contains, forgiving small spelling slips. Short words such as
    /// a part number "I" weigh less than the words of the name.
    /// </summary>
    public static double Similarity(string official, string written)
    {
        var expected = Words(official);
        var found = Words(written);
        if (expected.Count == 0 || found.Count == 0) return 0;
        if (Same(official, written)) return 1;
        static bool Alike(string a, string b) => a == b || (a.Length > 3 && Distance(a, b) <= (a.Length > 6 ? 2 : 1));
        static int Weight(string word) => Math.Min(word.Length, 4);
        var matched = expected.Where(e => found.Any(f => Alike(e, f))).Sum(Weight);
        var extra = found.Where(f => !expected.Any(e => Alike(e, f))).Sum(Weight);
        return (double)matched / (expected.Sum(Weight) + extra * 0.5);
    }

    /// <summary>Candidates write "Civil" for Civil Technology, or the technology code.</summary>
    public static bool SameTechnology(string code, string name, string written)
    {
        static string Bare(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\b(technology|tech|trade)\b", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
        return Same(code, written) || Same(name, written) || Similarity(Bare(name), Bare(written)) >= 0.75;
    }

    private static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit));

    private static List<string> Words(string text) =>
        [.. text.ToLowerInvariant().Split([' ', ',', '-', '.', '/', '(', ')', '&'], StringSplitOptions.RemoveEmptyEntries).Where(w => w.Any(char.IsLetterOrDigit))];

    private static int Distance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            previous = current;
        }
        return previous[b.Length];
    }
}
