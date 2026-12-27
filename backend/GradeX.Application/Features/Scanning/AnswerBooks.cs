using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Scanning;

public sealed record AnswerBookListItemDto(int Id, string Code, int BatchId, string BatchNumber, string? BarcodeSerial, BarcodeValidation? BarcodeValidation,
    string? RollNumber, string? CandidateName, string SubjectCode, string PaperType, int PageCount, int WrittenPages, int BlankPages, int UnaccountedPages,
    InventoryStatus InventoryStatus, AnswerBookStatus Status, string? StatusReason, int OpenExceptions, int CriticalExceptions, DateTime CreatedAt, DateTime? ProcessedAt);
/// <summary>Kind: which scanning step brought the file. FromPage: its first page within the stored original.</summary>
public sealed record ScannedFileDto(int Id, string FileName, string ContentType, long SizeBytes, int PageCount, string Sha256, ScannedFileStatus Status, string? Error,
    DateTime UploadedAt, string? UploadedBy, ScannedFileKind Kind = ScannedFileKind.Book, int FromPage = 1);
public sealed record CoverFieldDto(CoverField Field, string Label, string? Value, string? ExtractedValue, decimal? Confidence, string? Evidence, bool HasImage,
    bool IsConfirmed, bool NeedsReview, bool IsRequired);
public sealed record CheckDto(string Name, CheckResult Result);
public sealed record VerificationDto(int Id, DateTime VerifiedAt, string? RequestedBy, CheckResult Outcome, IReadOnlyList<CheckDto> Checks, IReadOnlyList<VerificationFinding> Findings);
public sealed record AnswerBookDto(int Id, string Code, AnswerBookStatus Status, string? StatusReason,
    int BatchId, string BatchNumber, BatchStatus BatchStatus, int ExaminationId, string ExaminationCode, string ExaminationName, string Session,
    int PaperId, string PaperTitle, string SubjectCode, string SubjectName, string PaperType, DateOnly? ExamDate, int? PaperVersionId, int? PaperVersionNumber,
    string? BarcodeSerial, BarcodeValidation? BarcodeValidation, string? BarcodeMessage, int? BarcodeInventoryId,
    string? RollNumber, int? RegistrationId, int? CandidateId, string? CandidateName, string? RegistrationNumber, string? FatherName, string? Technology, int? RegistrationSubjectId,
    int PageCount, int WrittenPages, int BlankPages, int UnaccountedPages, InventoryStatus InventoryStatus, string? InventoryNote,
    IReadOnlyList<ScannedFileDto> Files, IReadOnlyList<CoverFieldDto> CoverFields, VerificationDto? Verification, int OpenExceptions, int CriticalExceptions,
    DateTime CreatedAt, string? UploadedBy, DateTime? ProcessedAt, DateTime? VerifiedAt, DateTime? ApprovedAt, string? ApprovedBy, DateTime? ReadyAt,
    DateTime? RejectedAt, string? RejectedBy, bool IsProcessing, byte[] RowVersion);
public sealed record AnswerBookPageDto(int Id, int ScanSequence, int? DocumentPageNumber, int ScannedFileId, int FilePage, bool IsCover, PageClassification Classification,
    PageContent DetectedContent, decimal Confidence, decimal InkCoverage, decimal Sharpness, decimal Contrast, Readability Readability, int RotationDegrees, bool IsDamaged,
    int? DuplicateOfSequence, string? Note, bool IsAccountedFor, bool IsReviewed, string? ReviewedBy, DateTime? ReviewedAt, IReadOnlyList<AnomalyDto> Anomalies,
    string? BarcodeValue, PageBarcodeStatus BarcodeStatus, int? BarcodePageNumber);
public sealed record AnomalyDto(int Id, int? PageId, AnomalyType Type, AnomalyStatus Status, string Description, DateTime DetectedAt, string? Resolution);
public sealed record PageInventoryDto(int AnswerBookId, string Code, int Received, int Written, int Blank, int Flagged, int Unaccounted, InventoryStatus Status, string? Note,
    IReadOnlyList<AnswerBookPageDto> Pages, IReadOnlyList<AnomalyDto> BookAnomalies);
public sealed record BarcodeRecordDto(int Id, string? Serial, BarcodeSource Source, decimal? Confidence, string? Format, int? PageSequence, bool HasImage, string? Evidence,
    BarcodeValidation Validation, string? Reason, string? UserName, DateTime RecordedAt);
public sealed record CoverChangeDto(int Id, CoverField Field, CoverFieldChangeType Type, string? OldValue, string? NewValue, decimal? OriginalConfidence, string? Reason,
    string? UserName, DateTime OccurredAt);
public sealed record ClassificationChangeDto(int Id, int PageId, int ScanSequence, PageClassification? OldClassification, PageClassification NewClassification,
    ClassificationSource Source, decimal? Confidence, string? Reason, string? UserName, DateTime OccurredAt);
public sealed record ProcessingJobDto(int Id, JobStatus Status, int Attempts, string? Engine, string? Error, DateTime RequestedAt, string? RequestedBy, DateTime? CompletedAt);
public sealed record ApprovalRecordDto(int Id, ApprovalDecision Decision, string? Comment, string DecidedBy, DateTime DecidedAt);
public sealed record AnswerBookHistoryDto(IReadOnlyList<BarcodeRecordDto> Barcodes, IReadOnlyList<CoverChangeDto> CoverChanges,
    IReadOnlyList<ClassificationChangeDto> Classifications, IReadOnlyList<VerificationDto> Verifications, IReadOnlyList<ProcessingJobDto> Jobs,
    IReadOnlyList<ApprovalRecordDto> Approvals);
/// <summary>Size: set when the content was too large to read.</summary>
public sealed record UploadFileInput(string FileName, byte[] Content, long? Size = null)
{
    public const int MaximumBytes = 50 * 1024 * 1024;
}
public sealed record UploadedFileDto(string FileName, long SizeBytes, int PageCount, int? AnswerBookId, string? AnswerBookCode, string? Error);
public sealed record UploadResultDto(int Accepted, int Failed, IReadOnlyList<UploadedFileDto> Files);

public sealed record GetAnswerBooksQuery(string? Search = null, int? BatchId = null, int? ExaminationId = null, AnswerBookStatus? Status = null,
    int Page = 1, int PageSize = 10) : IRequest<PagedResult<AnswerBookListItemDto>>, IPagedQuery;
public sealed record GetAnswerBookQuery(int Id) : IRequest<AnswerBookDto>;
public sealed record GetPageInventoryQuery(int Id) : IRequest<PageInventoryDto>;
public sealed record GetAnswerBookHistoryQuery(int Id) : IRequest<AnswerBookHistoryDto>;
/// <summary>Full: the page rendered from the original. Otherwise the stored thumbnail.</summary>
public sealed record GetPageImageQuery(int Id, int PageId, bool Full) : IRequest<StoredImageDto>;
public sealed record GetCoverFieldImageQuery(int Id, CoverField Field) : IRequest<StoredImageDto>;
public sealed record GetBarcodeImageQuery(int Id, int BarcodeId) : IRequest<StoredImageDto>;
public sealed record DownloadScannedFileQuery(int Id, int FileId) : IRequest<StoredImageDto>;
public sealed record StoredImageDto(byte[] Content, string ContentType, string? FileName = null);

/// <summary>A PDF is one answer book. Images become one book together when CombineImages is set, in the order given.</summary>
public sealed record UploadAnswerBooksCommand(int BatchId, IReadOnlyList<UploadFileInput> Files, bool CombineImages) : IRequest<UploadResultDto>;
public sealed record ReprocessAnswerBookCommand(int Id) : IRequest;
public sealed record VerifyAnswerBookCommand(int Id) : IRequest;
/// <summary>Types the serial number printed on the book when the barcode could not be read, or was read wrongly.</summary>
public sealed record EnterBarcodeCommand(int Id, string Serial, string Reason, byte[] RowVersion) : IRequest<BarcodeValidation>;
public sealed record CoverFieldInput(CoverField Field, string? Value, bool IsConfirmed);
/// <summary>Saves the cover form. Changing a value read from the cover needs a reason; confirming one does not.</summary>
public sealed record SaveCoverFieldsCommand(int Id, IReadOnlyList<CoverFieldInput> Fields, string? Reason, byte[] RowVersion) : IRequest;
/// <summary>Settles what a page is after looking at it.</summary>
public sealed record ClassifyPageCommand(int Id, int PageId, PageClassification Classification, string Reason, int? DocumentPageNumber) : IRequest;
/// <summary>Records evidence about missing sheets. Complete clears an earlier record and lets the pages decide.</summary>
public sealed record RecordInventoryCommand(int Id, InventoryStatus Status, string? Note) : IRequest;

internal sealed class GetAnswerBooksValidator : AbstractValidator<GetAnswerBooksQuery>
{
    public GetAnswerBooksValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class UploadAnswerBooksValidator : AbstractValidator<UploadAnswerBooksCommand>
{
    public const int MaximumFiles = 50;
    public UploadAnswerBooksValidator()
    {
        RuleFor(c => c.Files).NotEmpty().WithMessage("Choose at least one file.").Must(f => f.Count <= MaximumFiles).WithMessage($"Upload at most {MaximumFiles} files at a time.");
    }
}
internal sealed class EnterBarcodeValidator : AbstractValidator<EnterBarcodeCommand>
{
    public EnterBarcodeValidator()
    {
        RuleFor(c => c.Serial).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9 -]+$").WithMessage("Use letters, numbers and - only.");
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(500);
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class SaveCoverFieldsValidator : AbstractValidator<SaveCoverFieldsCommand>
{
    public SaveCoverFieldsValidator()
    {
        RuleFor(c => c.Fields).NotNull();
        RuleForEach(c => c.Fields).ChildRules(f =>
        {
            f.RuleFor(x => x.Field).IsInEnum().NotEqual(CoverField.BarcodeSerial).WithMessage("Enter the barcode with its own form, so it is checked against the inventory.");
            f.RuleFor(x => x.Value).MaximumLength(300);
        });
        RuleFor(c => c.Fields).Must(f => f.Select(x => x.Field).Distinct().Count() == f.Count).When(c => c.Fields is not null).WithMessage("A field was sent twice.");
        RuleFor(c => c.Reason).MaximumLength(500);
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class ClassifyPageValidator : AbstractValidator<ClassifyPageCommand>
{
    public ClassifyPageValidator()
    {
        RuleFor(c => c.Classification).IsInEnum().Must(c => c is PageClassification.Written or PageClassification.Blank or PageClassification.Unreadable
            or PageClassification.Damaged or PageClassification.SuspectedDuplicate).WithMessage("Settle a page as written, blank, unreadable, damaged or a duplicate.");
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(500);
        RuleFor(c => c.DocumentPageNumber).InclusiveBetween(1, 999);
    }
}
internal sealed class RecordInventoryValidator : AbstractValidator<RecordInventoryCommand>
{
    public RecordInventoryValidator()
    {
        RuleFor(c => c.Status).IsInEnum().NotEqual(InventoryStatus.Uncertain).WithMessage("Choose complete, suspected incomplete or confirmed missing.");
        RuleFor(c => c.Note).NotEmpty().When(c => c.Status != InventoryStatus.Complete)
            .WithMessage("Describe the evidence, such as a torn stub or the number of sheets in the physical book.").MaximumLength(500);
    }
}

/// <summary>Labels and value rules of the cover form.</summary>
public static class CoverFields
{
    public static string Label(CoverField field) => field switch
    {
        CoverField.BarcodeSerial => "Answer book serial (barcode)", CoverField.RollNumber => "Roll number in figures", CoverField.RollNumberInWords => "Roll number in words",
        CoverField.ExaminationName => "Name of the examination", CoverField.ExamDate => "Date", CoverField.SubjectName => "Subject", CoverField.SubjectCode => "Subject code",
        CoverField.Technology => "Technology or trade", CoverField.PaperType => "Paper (A or B)", CoverField.CandidateSignature => "Candidate's signature",
        CoverField.SuperintendentSignature => "Superintendent's signature", CoverField.MarksTable => "Marks table", _ => field.ToString()
    };

    /// <summary>Puts a typed value in the form the checks expect, or explains what is wrong with it.</summary>
    public static string? Normalize(CoverField field, string? value)
    {
        value = value.NullIfBlank();
        if (value is null) return null;
        return field switch
        {
            CoverField.RollNumber => value.Replace(" ", "").ToUpperInvariant(),
            CoverField.PaperType => value.ToUpperInvariant() is var t && t.Length <= 5 ? t : throw new BusinessRuleException("The paper is one letter, such as A or B."),
            CoverField.ExamDate => DateOnly.TryParseExact(value, ["yyyy-MM-dd", "dd-MM-yyyy", "dd/MM/yyyy", "d-M-yyyy", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : throw new BusinessRuleException("Enter the date as day-month-year, such as 15-06-2026."),
            CoverField.CandidateSignature or CoverField.SuperintendentSignature => value is "Present" or "Not found" ? value : throw new BusinessRuleException("A signature is Present or Not found."),
            CoverField.MarksTable => value is "Blank" or "Has entries" ? value : throw new BusinessRuleException("The marks table is Blank or Has entries."),
            CoverField.SubjectCode => value.ToUpperInvariant(),
            _ => value
        };
    }
}

internal sealed class AnswerBookQueries(IApplicationDbContext db, IDocumentStorage storage, IDocumentInspector inspector, AuditService audit) :
    IRequestHandler<GetAnswerBooksQuery, PagedResult<AnswerBookListItemDto>>, IRequestHandler<GetAnswerBookQuery, AnswerBookDto>,
    IRequestHandler<GetPageInventoryQuery, PageInventoryDto>, IRequestHandler<GetAnswerBookHistoryQuery, AnswerBookHistoryDto>,
    IRequestHandler<GetPageImageQuery, StoredImageDto>, IRequestHandler<GetCoverFieldImageQuery, StoredImageDto>, IRequestHandler<GetBarcodeImageQuery, StoredImageDto>,
    IRequestHandler<DownloadScannedFileQuery, StoredImageDto>
{
    public Task<PagedResult<AnswerBookListItemDto>> Handle(GetAnswerBooksQuery q, CancellationToken ct)
    {
        var books = db.AnswerBooks.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            books = books.Where(b => b.Code.Contains(search) || (b.BarcodeSerial != null && b.BarcodeSerial.Contains(search)) || (b.RollNumber != null && b.RollNumber.Contains(search))
                || (b.Candidate != null && b.Candidate.FullName.Contains(search)) || b.Batch.BatchNumber.Contains(search));
        if (q.BatchId is { } batchId) books = books.Where(b => b.BatchId == batchId);
        if (q.ExaminationId is { } examinationId) books = books.Where(b => b.ExaminationId == examinationId);
        if (q.Status is { } status) books = books.Where(b => b.Status == status);
        return books.OrderByDescending(b => b.Id).Select(b => new AnswerBookListItemDto(b.Id, b.Code, b.BatchId, b.Batch.BatchNumber, b.BarcodeSerial, b.BarcodeValidation,
            b.RollNumber, b.Candidate!.FullName, b.Paper.Subject.Code, b.Paper.PaperType, b.PageCount, b.WrittenPages, b.BlankPages, b.UnaccountedPages, b.InventoryStatus,
            b.Status, b.StatusReason, b.Exceptions.Count(e => e.Status == ExceptionStatus.Open),
            b.Exceptions.Count(e => e.Status == ExceptionStatus.Open && e.Severity == ExceptionSeverity.Critical), b.CreatedAt, b.ProcessedAt)).ToPagedResultAsync(q, ct);
    }

    public async Task<AnswerBookDto> Handle(GetAnswerBookQuery q, CancellationToken ct)
    {
        var b = await db.AnswerBooks.AsNoTracking().Include(x => x.Batch).ThenInclude(x => x.Examination).ThenInclude(e => e.AcademicSession)
            .Include(x => x.Paper).ThenInclude(p => p.Subject).Include(x => x.PaperVersion).Include(x => x.Candidate)
            .Include(x => x.Registration).ThenInclude(r => r!.Technology).FirstOrDefaultAsync(x => x.Id == q.Id, ct) ?? throw new NotFoundException("Answer book");
        var files = await db.ScannedFiles.AsNoTracking().Where(f => f.AnswerBookId == b.Id).OrderBy(f => f.Position).ToListAsync(ct);
        var fields = await db.CoverFields.AsNoTracking().Where(f => f.AnswerBookId == b.Id).ToListAsync(ct);
        var verification = await db.BookletVerificationRecords.AsNoTracking().Where(v => v.AnswerBookId == b.Id).OrderByDescending(v => v.Id).FirstOrDefaultAsync(ct);
        var exceptions = await db.BookletExceptions.Where(e => e.AnswerBookId == b.Id && e.Status == ExceptionStatus.Open).Select(e => e.Severity).ToListAsync(ct);
        var userIds = files.Select(f => f.CreatedBy).Append(b.ApprovedBy).Append(b.RejectedBy).Append(verification?.RequestedBy).OfType<int>().Distinct().ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var busy = b.IsBusy || await db.ProcessingJobs.AnyAsync(j => j.AnswerBookId == b.Id && (j.Status == JobStatus.Queued || j.Status == JobStatus.Running), ct);
        return new AnswerBookDto(b.Id, b.Code, b.Status, b.StatusReason, b.BatchId, b.Batch.BatchNumber, b.Batch.Status, b.ExaminationId, b.Batch.Examination.Code,
            b.Batch.Examination.Name, b.Batch.Examination.AcademicSession.Name, b.PaperId, b.Paper.Title, b.Paper.Subject.Code, b.Paper.Subject.Name, b.Paper.PaperType,
            b.Paper.ExamDate, b.PaperVersionId, b.PaperVersion?.VersionNumber, b.BarcodeSerial, b.BarcodeValidation,
            b.BarcodeValidation is { } validation ? BookletVerifier.BarcodeMessage(validation, b.BarcodeSerial) : null, b.BarcodeInventoryId,
            b.RollNumber, b.RegistrationId, b.CandidateId, b.Candidate?.FullName, b.Candidate?.RegistrationNumber, b.Candidate?.FatherName, b.Registration?.Technology.Name,
            b.RegistrationSubjectId, b.PageCount, b.WrittenPages, b.BlankPages, b.UnaccountedPages, b.InventoryStatus, b.InventoryNote,
            [.. files.Select(f => ToDto(f, names))], [.. Enum.GetValues<CoverField>().Select(name => ToDto(name, fields.FirstOrDefault(f => f.Field == name)))],
            verification is null ? null : ToDto(verification, names), exceptions.Count, exceptions.Count(s => s == ExceptionSeverity.Critical),
            b.CreatedAt, names.GetValueOrDefault(files.FirstOrDefault()?.CreatedBy ?? 0), b.ProcessedAt, b.VerifiedAt, b.ApprovedAt, names.GetValueOrDefault(b.ApprovedBy ?? 0),
            b.ReadyAt, b.RejectedAt, names.GetValueOrDefault(b.RejectedBy ?? 0), busy, b.RowVersion);
    }

    internal static ScannedFileDto ToDto(ScannedFile f, IReadOnlyDictionary<int, string> names) =>
        new(f.Id, f.FileName, f.ContentType, f.SizeBytes, f.PageCount, f.Sha256, f.Status, f.Error, f.CreatedAt, names.GetValueOrDefault(f.CreatedBy ?? 0), f.Kind, f.FromPage);

    private static CoverFieldDto ToDto(CoverField name, CoverFieldValue? f) => new(name, CoverFields.Label(name), f?.Value, f?.ExtractedValue, f?.Confidence, f?.Evidence,
        f?.ImageKey is not null, f?.IsConfirmed ?? false, f?.NeedsReview ?? BookletVerifier.RequiredFields.Contains(name), BookletVerifier.RequiredFields.Contains(name));

    internal static VerificationDto ToDto(BookletVerificationRecord v, IReadOnlyDictionary<int, string> names) => new(v.Id, v.VerifiedAt,
        v.RequestedBy is { } id ? names.GetValueOrDefault(id) : null, v.Outcome,
        [
            new(BookletVerifier.BarcodeCheck, v.BarcodeIntegrity), new(BookletVerifier.CandidateCheck, v.CandidateMatch), new(BookletVerifier.ExaminationCheck, v.ExaminationMatch),
            new(BookletVerifier.SubjectCheck, v.SubjectMatch), new(BookletVerifier.PaperCheck, v.PaperMatch), new(BookletVerifier.QualityCheck, v.CoverDataQuality)
        ],
        JsonSerializer.Deserialize<List<VerificationFinding>>(v.Findings, JsonSerializerOptions.Web) ?? []);

    public async Task<PageInventoryDto> Handle(GetPageInventoryQuery q, CancellationToken ct)
    {
        var b = await db.AnswerBooks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == q.Id, ct) ?? throw new NotFoundException("Answer book");
        var pages = await db.AnswerBookPages.AsNoTracking().Where(p => p.AnswerBookId == b.Id).OrderBy(p => p.ScanSequence).ToListAsync(ct);
        var anomalies = await db.PageAnomalies.AsNoTracking().Where(a => a.AnswerBookId == b.Id).OrderBy(a => a.Id)
            .Select(a => new AnomalyDto(a.Id, a.PageId, a.Type, a.Status, a.Description, a.DetectedAt, a.Resolution)).ToListAsync(ct);
        var reviewers = pages.Select(p => p.ReviewedBy).OfType<int>().Distinct().ToList();
        var names = await db.Users.Where(u => reviewers.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var sequence = pages.ToDictionary(p => p.Id, p => p.ScanSequence);
        return new PageInventoryDto(b.Id, b.Code, b.PageCount, pages.Count(p => p.Classification == PageClassification.Written),
            pages.Count(p => p.Classification == PageClassification.Blank),
            pages.Count(p => p.IsAccountedFor && p.Classification is not (PageClassification.Written or PageClassification.Blank)), b.UnaccountedPages, b.InventoryStatus, b.InventoryNote,
            [.. pages.Select(p => new AnswerBookPageDto(p.Id, p.ScanSequence, p.DocumentPageNumber, p.ScannedFileId, p.FilePage, p.IsCover, p.Classification, p.DetectedContent,
                p.Confidence, p.InkCoverage, p.Sharpness, p.Contrast, p.Readability, p.RotationDegrees, p.IsDamaged,
                p.DuplicateOfPageId is { } of ? sequence.GetValueOrDefault(of) : null, p.Note, p.IsAccountedFor, p.IsReviewed,
                p.ReviewedBy is { } by ? names.GetValueOrDefault(by) : null, p.ReviewedAt, [.. anomalies.Where(a => a.PageId == p.Id)],
                p.BarcodeValue, p.BarcodeStatus, p.BarcodePageNumber))],
            [.. anomalies.Where(a => a.PageId is null)]);
    }

    public async Task<AnswerBookHistoryDto> Handle(GetAnswerBookHistoryQuery q, CancellationToken ct)
    {
        if (!await db.AnswerBooks.AnyAsync(b => b.Id == q.Id, ct)) throw new NotFoundException("Answer book");
        var barcodes = await db.AnswerBookBarcodes.AsNoTracking().Where(x => x.AnswerBookId == q.Id).OrderByDescending(x => x.Id).Select(x => new BarcodeRecordDto(x.Id, x.Serial,
            x.Source, x.Confidence, x.Format, x.PageSequence, x.ImageKey != null, x.Evidence, x.Validation, x.Reason, db.Users.Where(u => u.Id == x.UserId).Select(u => u.FullName).FirstOrDefault(), x.RecordedAt)).ToListAsync(ct);
        var cover = await db.CoverFieldCorrections.AsNoTracking().Where(x => x.AnswerBookId == q.Id).OrderByDescending(x => x.Id).Take(500).Select(x => new CoverChangeDto(x.Id, x.Field,
            x.Type, x.OldValue, x.NewValue, x.OriginalConfidence, x.Reason, db.Users.Where(u => u.Id == x.UserId).Select(u => u.FullName).FirstOrDefault(), x.OccurredAt)).ToListAsync(ct);
        var classes = await db.PageClassifications.AsNoTracking().Where(x => x.AnswerBookId == q.Id).OrderByDescending(x => x.Id).Take(500).Join(db.AnswerBookPages,
            x => x.PageId, p => p.Id, (x, p) => new ClassificationChangeDto(x.Id, x.PageId, p.ScanSequence, x.OldClassification, x.NewClassification, x.Source, x.Confidence,
                x.Reason, db.Users.Where(u => u.Id == x.UserId).Select(u => u.FullName).FirstOrDefault(), x.OccurredAt)).ToListAsync(ct);
        var runs = await db.BookletVerificationRecords.AsNoTracking().Where(x => x.AnswerBookId == q.Id).OrderByDescending(x => x.Id).Take(50).ToListAsync(ct);
        var runUsers = runs.Select(r => r.RequestedBy).OfType<int>().Distinct().ToList();
        var names = await db.Users.Where(u => runUsers.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var jobs = await db.ProcessingJobs.AsNoTracking().Where(x => x.AnswerBookId == q.Id).OrderByDescending(x => x.Id).Select(x => new ProcessingJobDto(x.Id, x.Status, x.Attempts,
            x.Engine, x.Error, x.RequestedAt, db.Users.Where(u => u.Id == x.RequestedBy).Select(u => u.FullName).FirstOrDefault(), x.CompletedAt)).ToListAsync(ct);
        var approvals = await db.BookletApprovalRecords.AsNoTracking().Where(x => x.AnswerBookId == q.Id).OrderByDescending(x => x.Id).Select(x => new ApprovalRecordDto(x.Id,
            x.Decision, x.Comment, db.Users.Where(u => u.Id == x.DecidedBy).Select(u => u.FullName).FirstOrDefault()!, x.DecidedAt)).ToListAsync(ct);
        return new AnswerBookHistoryDto(barcodes, cover, classes, [.. runs.Select(r => ToDto(r, names))], jobs, approvals);
    }

    public async Task<StoredImageDto> Handle(GetPageImageQuery q, CancellationToken ct)
    {
        var page = await db.AnswerBookPages.AsNoTracking().Include(p => p.ScannedFile).FirstOrDefaultAsync(p => p.Id == q.PageId && p.AnswerBookId == q.Id, ct)
            ?? throw new NotFoundException("Page");
        if (!q.Full && page.ThumbnailKey is not null) return new StoredImageDto(await storage.ReadAsync(page.ThumbnailKey, ct), "image/jpeg");
        var content = await storage.ReadAsync(page.ScannedFile.StorageKey, ct);
        return new StoredImageDto(inspector.RenderPage(content, page.ScannedFile.ContentType, page.FilePage), "image/png");
    }

    public async Task<StoredImageDto> Handle(GetCoverFieldImageQuery q, CancellationToken ct)
    {
        var key = await db.CoverFields.Where(f => f.AnswerBookId == q.Id && f.Field == q.Field).Select(f => f.ImageKey).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Field image");
        return new StoredImageDto(await storage.ReadAsync(key, ct), "image/png");
    }

    public async Task<StoredImageDto> Handle(GetBarcodeImageQuery q, CancellationToken ct)
    {
        var key = await db.AnswerBookBarcodes.Where(b => b.AnswerBookId == q.Id && b.Id == q.BarcodeId).Select(b => b.ImageKey).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Barcode image");
        return new StoredImageDto(await storage.ReadAsync(key, ct), "image/png");
    }

    public async Task<StoredImageDto> Handle(DownloadScannedFileQuery q, CancellationToken ct)
    {
        var file = await db.ScannedFiles.FirstOrDefaultAsync(f => f.Id == q.FileId && f.AnswerBookId == q.Id && f.Status != ScannedFileStatus.Removed, ct) ?? throw new NotFoundException("Scanned file");
        var content = await storage.ReadAsync(file.StorageKey, ct);
        audit.AddFor(file, AuditActions.AnswerBookOriginalOpened, $"Downloaded the original scan {file.FileName}.", new { answerBookId = q.Id });
        await db.SaveChangesAsync(ct);
        return new StoredImageDto(content, file.ContentType, file.FileName);
    }
}

internal sealed class AnswerBookCommands(IApplicationDbContext db, IDocumentStorage storage, IAnswerBookReader reader, IScanProcessingQueue queue, BookletVerifier verifier,
    AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<UploadAnswerBooksCommand, UploadResultDto>, IRequestHandler<ReprocessAnswerBookCommand>, IRequestHandler<VerifyAnswerBookCommand>,
    IRequestHandler<EnterBarcodeCommand, BarcodeValidation>, IRequestHandler<SaveCoverFieldsCommand>, IRequestHandler<ClassifyPageCommand>, IRequestHandler<RecordInventoryCommand>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<UploadResultDto> Handle(UploadAnswerBooksCommand c, CancellationToken ct)
    {
        var batch = await db.ScanningBatches.FirstOrDefaultAsync(b => b.Id == c.BatchId, ct) ?? throw new NotFoundException("Batch");
        if (batch.Status != BatchStatus.Open) throw new BusinessRuleException(batch.Status == BatchStatus.Draft ? "Open the batch before uploading." : "This batch is closed. Resume it to upload more.");
        var results = new UploadedFileDto[c.Files.Count];
        var accepted = new List<(int Index, string Name, byte[] Content, DocumentInfo Info, string Hash)>();
        for (var i = 0; i < c.Files.Count; i++)
        {
            var file = c.Files[i];
            var name = CleanName(file.FileName);
            string? error = null;
            DocumentInfo? info = null;
            string? hash = null;
            if (file.Size > UploadFileInput.MaximumBytes || file.Content.Length > UploadFileInput.MaximumBytes) error = "The file is larger than 50 MB.";
            else if (file.Content.Length == 0) error = "The file is empty.";
            else
            {
                try { info = reader.Inspect(file.Content); }
                catch (BusinessRuleException ex) { error = ex.Message; }
                hash = Convert.ToHexString(SHA256.HashData(file.Content));
                if (error is null && accepted.Any(a => a.Hash == hash)) error = "The same file is in this upload twice.";
                if (error is null && await db.ScannedFiles.Where(f => f.Sha256 == hash && f.Status != ScannedFileStatus.Removed)
                        .Select(f => new { f.FileName, Book = f.AnswerBook == null ? null : f.AnswerBook.Code }).FirstOrDefaultAsync(ct) is { } same)
                    error = same.Book is null ? $"This scan was already uploaded as {same.FileName}." : $"This scan was already uploaded as {same.FileName} (answer book {same.Book}).";
            }
            results[i] = new UploadedFileDto(name, file.Size ?? file.Content.LongLength, info?.PageCount ?? 0, null, null, error);
            if (error is null) accepted.Add((i, name, file.Content, info!, hash!));
        }

        // A PDF is a book; images make one book together only when asked to.
        var groups = c.CombineImages
            ? accepted.Where(a => a.Info.ContentType == "application/pdf").Select(a => new[] { a }).Append([.. accepted.Where(a => a.Info.ContentType != "application/pdf")])
            : accepted.Select(a => new[] { a });
        foreach (var group in groups.Where(g => g.Length > 0))
        {
            var pages = group.Sum(g => g.Info.PageCount);
            if (pages > reader.MaximumPages)
            {
                foreach (var g in group) results[g.Index] = results[g.Index] with { Error = $"Together these images have {pages} pages; an answer book may have at most {reader.MaximumPages}." };
                continue;
            }
            var keys = new List<string>();
            try
            {
                foreach (var g in group) keys.Add(await storage.SaveAsync(g.Content, ct));
                var book = new AnswerBook
                {
                    Code = $"NEW-{Guid.NewGuid():N}"[..30], BatchId = batch.Id, ExaminationId = batch.ExaminationId, PaperId = batch.PaperId, Status = AnswerBookStatus.Uploaded,
                    StatusReason = "Waiting to be processed.", PageCount = 0
                };
                for (var i = 0; i < group.Length; i++)
                    book.Files.Add(new ScannedFile
                    {
                        Batch = batch, Position = i + 1, FileName = group[i].Name, ContentType = group[i].Info.ContentType, SizeBytes = group[i].Content.LongLength,
                        PageCount = group[i].Info.PageCount, Sha256 = group[i].Hash, StorageKey = keys[i], Status = ScannedFileStatus.Received
                    });
                db.AnswerBooks.Add(book);
                await db.InTransactionAsync(async () =>
                {
                    await db.SaveChangesAsync(ct);
                    book.Code = $"AB-{Now.Year}-{book.Id:000000}";
                    db.ProcessingJobs.Add(new ProcessingJob { AnswerBookId = book.Id, Status = JobStatus.Queued, RequestedAt = Now, RequestedBy = currentUser.UserId });
                    audit.AddFor(book, AuditActions.AnswerBookUploaded, $"Uploaded answer book {book.Code} to batch {batch.BatchNumber} ({pages} pages).",
                        new { files = group.Select(g => new { g.Name, g.Hash, g.Info.PageCount }) });
                    await db.SaveChangesAsync(ct);
                }, ct);
                foreach (var g in group) results[g.Index] = results[g.Index] with { AnswerBookId = book.Id, AnswerBookCode = book.Code };
            }
            catch (Exception ex) when (ex is DbUpdateException or BusinessRuleException)
            {
                foreach (var key in keys) storage.Delete(key);
                db.ClearChanges();
                batch = await db.ScanningBatches.FirstAsync(b => b.Id == c.BatchId, ct);
                foreach (var g in group) results[g.Index] = results[g.Index] with { Error = "This file could not be saved. It may have been uploaded at the same moment by someone else." };
            }
        }
        queue.Notify();
        return new UploadResultDto(results.Count(r => r.Error is null), results.Count(r => r.Error is not null), results);
    }

    public async Task Handle(ReprocessAnswerBookCommand c, CancellationToken ct)
    {
        var book = await LoadWorkableAsync(c.Id, ct);
        if (await db.ProcessingJobs.AnyAsync(j => j.AnswerBookId == book.Id && (j.Status == JobStatus.Queued || j.Status == JobStatus.Running), ct))
            throw new BusinessRuleException("This answer book is already waiting to be processed.");
        db.ProcessingJobs.Add(new ProcessingJob { AnswerBookId = book.Id, Status = JobStatus.Queued, RequestedAt = Now, RequestedBy = currentUser.RequireUserId() });
        (book.Status, book.StatusReason) = (AnswerBookStatus.Uploaded, "Waiting to be processed again. Values a person entered are kept.");
        audit.AddFor(book, AuditActions.AnswerBookReprocessed, $"Asked for answer book {book.Code} to be processed again.");
        await db.SaveChangesAsync(ct);
        queue.Notify();
    }

    public async Task Handle(VerifyAnswerBookCommand c, CancellationToken ct)
    {
        var book = await LoadWorkableAsync(c.Id, ct);
        var record = await verifier.VerifyAsync(book, currentUser.RequireUserId(), ct);
        audit.AddFor(book, AuditActions.AnswerBookVerified, $"Checked answer book {book.Code} against the PBTE records: {record.Outcome}.", new { status = book.Status.ToString() });
        await db.SaveChangesAsync(ct);
    }

    public async Task<BarcodeValidation> Handle(EnterBarcodeCommand c, CancellationToken ct)
    {
        var book = await LoadWorkableAsync(c.Id, ct);
        book.EnsureUnchanged(c.RowVersion);
        var serial = BookletVerifier.NormalizeSerial(c.Serial)!;
        var previous = book.BarcodeSerial;
        var validation = await verifier.ValidateBarcodeAsync(book, serial, ct);
        book.Barcodes.Add(new AnswerBookBarcode
        {
            Serial = serial, Source = BarcodeSource.Manual, Validation = validation, Reason = c.Reason.Trim(), UserId = currentUser.RequireUserId(), RecordedAt = Now,
            Evidence = "Typed from the serial number printed on the book."
        });
        var field = book.CoverFields.FirstOrDefault(f => f.Field == CoverField.BarcodeSerial);
        if (field is null) book.CoverFields.Add(field = new CoverFieldValue { Field = CoverField.BarcodeSerial });
        book.CoverCorrections.Add(new CoverFieldCorrection
        {
            Field = CoverField.BarcodeSerial, Type = field.Value == serial ? CoverFieldChangeType.Confirmed : CoverFieldChangeType.Corrected, OldValue = field.Value, NewValue = serial,
            OriginalConfidence = field.Confidence, Reason = c.Reason.Trim(), UserId = currentUser.RequireUserId(), OccurredAt = Now
        });
        (field.Value, field.IsConfirmed, field.ConfirmedBy, field.ConfirmedAt) = (serial, true, currentUser.RequireUserId(), Now);
        await verifier.VerifyAsync(book, currentUser.RequireUserId(), ct);
        audit.AddFor(book, AuditActions.AnswerBookBarcodeEntered, $"Entered barcode {serial} for answer book {book.Code}: {validation}.",
            new { previous, serial, validation = validation.ToString(), reason = c.Reason.Trim() });
        await SaveAsync(ct);
        return validation;
    }

    public async Task Handle(SaveCoverFieldsCommand c, CancellationToken ct)
    {
        var book = await LoadWorkableAsync(c.Id, ct);
        book.EnsureUnchanged(c.RowVersion);
        var userId = currentUser.RequireUserId();
        var reason = c.Reason.NullIfBlank();
        var changed = new List<object>();
        foreach (var input in c.Fields)
        {
            var value = CoverFields.Normalize(input.Field, input.Value);
            var field = book.CoverFields.FirstOrDefault(f => f.Field == input.Field);
            if (field is null) book.CoverFields.Add(field = new CoverFieldValue { Field = input.Field });
            var edited = field.Value != value;
            var confirm = value is not null && (edited || input.IsConfirmed);
            if (!edited && field.IsConfirmed == confirm) continue;
            if (edited && reason is null)
                throw new BusinessRuleException($"Say why {CoverFields.Label(input.Field).ToLowerInvariant()} was changed from what was read.");
            if (edited || confirm)
                book.CoverCorrections.Add(new CoverFieldCorrection
                {
                    Field = input.Field, Type = edited ? CoverFieldChangeType.Corrected : CoverFieldChangeType.Confirmed, OldValue = field.Value, NewValue = value,
                    OriginalConfidence = field.Confidence, Reason = edited ? reason : null, UserId = userId, OccurredAt = Now
                });
            changed.Add(new { field = input.Field.ToString(), from = field.Value, to = value });
            // Typing a value is itself a confirmation.
            (field.Value, field.IsConfirmed, field.ConfirmedBy, field.ConfirmedAt) = (value, confirm, confirm ? userId : null, confirm ? Now : null);
        }
        if (changed.Count == 0) return;
        await verifier.VerifyAsync(book, userId, ct);
        audit.AddFor(book, AuditActions.AnswerBookCoverCorrected, $"Saved the cover details of answer book {book.Code}.", new { changed, reason });
        await SaveAsync(ct);
    }

    public async Task Handle(ClassifyPageCommand c, CancellationToken ct)
    {
        var book = await LoadWorkableAsync(c.Id, ct);
        var page = book.Pages.FirstOrDefault(p => p.Id == c.PageId) ?? throw new NotFoundException("Page");
        if (c.Classification == PageClassification.SuspectedDuplicate && page.DuplicateOfPageId is null)
            throw new BusinessRuleException("Only a page found to look like another one can be settled as a duplicate.");
        var userId = currentUser.RequireUserId();
        db.PageClassifications.Add(new PageClassificationChange
        {
            PageId = page.Id, AnswerBookId = book.Id, OldClassification = page.Classification, NewClassification = c.Classification, Source = ClassificationSource.Person,
            Reason = c.Reason.Trim(), UserId = userId, OccurredAt = Now
        });
        var old = page.Classification;
        (page.Classification, page.IsReviewed, page.ReviewedBy, page.ReviewedAt, page.DocumentPageNumber) = (c.Classification, true, userId, Now, c.DocumentPageNumber ?? page.DocumentPageNumber);
        await db.PageAnomalies.Where(a => a.AnswerBookId == book.Id).LoadAsync(ct);
        foreach (var anomaly in book.Anomalies.Where(a => a.PageId == page.Id && a.Status == AnomalyStatus.Open))
            (anomaly.Status, anomaly.ResolvedAt, anomaly.ResolvedBy, anomaly.Resolution) = (AnomalyStatus.Resolved, Now, userId, $"Page settled as {c.Classification}: {c.Reason.Trim()}");
        await verifier.VerifyAsync(book, userId, ct);
        audit.AddFor(book, AuditActions.AnswerBookPageClassified, $"Settled page {page.ScanSequence} of answer book {book.Code} as {c.Classification}.",
            new { page = page.ScanSequence, from = old.ToString(), to = c.Classification.ToString(), reason = c.Reason.Trim() });
        await SaveAsync(ct);
    }

    public async Task Handle(RecordInventoryCommand c, CancellationToken ct)
    {
        var book = await LoadWorkableAsync(c.Id, ct);
        var note = c.Note.NullIfBlank();
        var userId = currentUser.RequireUserId();
        await db.PageAnomalies.Where(a => a.AnswerBookId == book.Id).LoadAsync(ct);
        if (c.Status == InventoryStatus.Complete)
        {
            (book.InventoryStatus, book.InventoryNote) = (InventoryStatus.Uncertain, null);
            foreach (var anomaly in book.Anomalies.Where(a => a.PageId == null && a.Status == AnomalyStatus.Open && a.Type is AnomalyType.ConfirmedMissing or AnomalyType.SuspectedIncomplete))
                (anomaly.Status, anomaly.ResolvedAt, anomaly.ResolvedBy, anomaly.Resolution) = (AnomalyStatus.Resolved, Now, userId, note ?? "Cleared by a person.");
        }
        else
        {
            (book.InventoryStatus, book.InventoryNote) = (c.Status, note);
            book.Anomalies.Add(new PageAnomaly
            {
                Type = c.Status == InventoryStatus.ConfirmedMissing ? AnomalyType.ConfirmedMissing : AnomalyType.SuspectedIncomplete, Status = AnomalyStatus.Open,
                Description = $"Recorded by a person: {note}", DetectedAt = Now
            });
        }
        await verifier.VerifyAsync(book, userId, ct);
        audit.AddFor(book, AuditActions.AnswerBookInventoryRecorded, $"Recorded the page inventory of answer book {book.Code} as {c.Status}.", new { status = c.Status.ToString(), note });
        await SaveAsync(ct);
    }

    /// <summary>A book that is being processed or already decided cannot be changed.</summary>
    private async Task<AnswerBook> LoadWorkableAsync(int id, CancellationToken ct)
    {
        var book = await verifier.LoadAsync(id, ct);
        if (book.IsBusy) throw new BusinessRuleException("This answer book is being processed. Wait a moment.");
        if (book.IsFinal) throw new BusinessRuleException(book.Status == AnswerBookStatus.Rejected ? "This answer book was rejected." : "This answer book is approved, so it can no longer be changed.");
        return book;
    }

    /// <summary>Two books cannot hold one barcode or one candidate's subject; the database settles a race.</summary>
    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_AnswerBooks_", StringComparison.Ordinal) == true)
        {
            throw new ConflictException("Another answer book took this barcode or candidate at the same moment. Check the book again.");
        }
    }

    private static string CleanName(string fileName)
    {
        var name = Path.GetFileName((fileName ?? "").Replace('\\', '/')).Trim();
        if (name.Length == 0) name = "answer-book";
        return name.Length > 200 ? name[^200..] : name;
    }
}
