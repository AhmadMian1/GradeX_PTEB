using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;
using GradeX.Application.Common;
using GradeX.Application.Features.Scanning;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.FrontPages;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.FrontPages;

// Scanning a student answer sheet's front page on its own (user decision, 2026-12-30). The image is read on this server only,
// by the same local reader as answer books (barcode, then OCR of the printed form). Nothing that cannot be read is filled in.

public sealed record FrontPageListItemDto(int Id, string Number, FrontPageStatus Status, string? Barcode, string? SerialNumber, string? RollNumber,
    string? SubjectCode, int ToCheck, DateTime UploadedAt, string? UploadedBy, DateTime? SavedAt, string? SavedBy);

public sealed record FrontPageFieldDto(FrontPageField Field, string? ExtractedValue, double Confidence, FrontPageFieldState State, string? Evidence,
    string? Value, bool Corrected, bool Checked);

public sealed record FrontPageDto(int Id, string Number, FrontPageStatus Status, string FileName, string ContentType, long SizeBytes, string? Engine,
    string? ReadError, int ReadMilliseconds, IReadOnlyList<FrontPageFieldDto> Fields, bool SameRollAndSubjectAccepted, DateTime UploadedAt, string? UploadedBy,
    DateTime? SavedAt, string? SavedBy, DateTime? CancelledAt, string? CancelledBy, string? CancelReason, bool CanChange, byte[] RowVersion);

public sealed record FrontPageSummaryDto(int InReview, int SavedToday, int Saved);

public sealed record GetFrontPagesQuery(string? Search = null, FrontPageStatus? Status = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<FrontPageListItemDto>>, IPagedQuery;
public sealed record GetFrontPageQuery(int Id) : IRequest<FrontPageDto>;
public sealed record GetFrontPageImageQuery(int Id) : IRequest<StoredImageDto>;
public sealed record GetFrontPageSummaryQuery : IRequest<FrontPageSummaryDto>;

/// <summary>Stores the image encrypted, reads it, and opens a record for review. A failed reading still keeps the image.</summary>
public sealed record UploadFrontPageCommand(UploadFileInput File) : IRequest<FrontPageDto>;

public sealed record FrontPageFieldInput(FrontPageField Field, string? Value, bool Checked);
/// <param name="StartChecking">Step 1 of the three-step checking flow: the subject code is required and the answer book is opened for checking in the same transaction.</param>
public sealed record SaveFrontPageCommand(int Id, IReadOnlyList<FrontPageFieldInput> Fields, bool SameRollAndSubjectAccepted, byte[] RowVersion, bool StartChecking = false) : IRequest<FrontPageDto>;
public sealed record CancelFrontPageCommand(int Id, string? Reason, byte[] RowVersion) : IRequest;

internal sealed class GetFrontPagesValidator : AbstractValidator<GetFrontPagesQuery>
{
    public GetFrontPagesValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class SaveFrontPageValidator : AbstractValidator<SaveFrontPageCommand>
{
    public SaveFrontPageValidator()
    {
        RuleFor(c => c.Fields).NotNull().Must(f => f is null || f.Select(x => x.Field).Distinct().Count() == f.Count).WithMessage("Each detail can be sent once.");
        RuleForEach(c => c.Fields).ChildRules(f => { f.RuleFor(x => x.Field).IsInEnum(); f.RuleFor(x => x.Value).MaximumLength(300); });
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class CancelFrontPageValidator : AbstractValidator<CancelFrontPageCommand>
{
    public CancelFrontPageValidator() { RuleFor(c => c.Reason).MaximumLength(500); RuleFor(c => c.RowVersion).NotEmpty(); }
}

/// <summary>The checks a front page must pass before it is saved. Pure, so it is unit tested.</summary>
public static partial class FrontPageRules
{
    /// <summary>Below this a person must check a value (project rule: 85%).</summary>
    public const double Reliable = 0.85;
    public const int MaximumBytes = 15 * 1024 * 1024;
    public static readonly string[] Signatures = ["Present", "Not found"];
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yy", "d/M/yy"];

    [GeneratedRegex("^[A-Za-z0-9-]{4,30}$")] private static partial Regex SerialPattern();
    [GeneratedRegex("^[0-9]{4,12}$")] private static partial Regex RollPattern();

    public static FrontPageFieldState StateOf(string? value, double confidence) =>
        string.IsNullOrWhiteSpace(value) ? FrontPageFieldState.Missing : confidence >= Reliable ? FrontPageFieldState.Read : FrontPageFieldState.Unclear;

    /// <summary>Trims, removes inner spaces from numbers, and writes dates as yyyy-MM-dd and the paper as A or B. Empty becomes null.</summary>
    public static string? Normalize(FrontPageField field, string? value)
    {
        var text = string.IsNullOrWhiteSpace(value) ? null : Regex.Replace(value.Trim(), @"\s+", " ");
        if (text is null) return null;
        return field switch
        {
            FrontPageField.Barcode or FrontPageField.SerialNumber or FrontPageField.RollNumber => text.Replace(" ", "").ToUpperInvariant(),
            FrontPageField.PaperType or FrontPageField.SubjectCode => text.ToUpperInvariant(),
            FrontPageField.ExamDate => ParseDate(text) is { } date ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : text,
            _ => text
        };
    }

    public static DateOnly? ParseDate(string? text) =>
        DateOnly.TryParseExact(text?.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    /// <summary>The message for a value a person must confirm against the image; the screen offers a Checked tick for it.</summary>
    public const string ConfirmHint = "Check it against the image and tick Checked, or correct it.";

    /// <summary>
    /// Problems with the values a person is about to save, each on the detail it belongs to. Values must already be normalized.
    /// <paramref name="confirmed"/> are the details the person ticked as checked against the image.
    /// </summary>
    public static List<(FrontPageField Field, string Message)> Check(IReadOnlyDictionary<FrontPageField, string?> v, DateOnly today,
        IReadOnlySet<FrontPageField>? confirmed = null)
    {
        var problems = new List<(FrontPageField, string)>();
        string? Get(FrontPageField f) => v.TryGetValue(f, out var x) ? x : null;
        var (barcode, serial, roll) = (Get(FrontPageField.Barcode), Get(FrontPageField.SerialNumber), Get(FrontPageField.RollNumber));

        if (barcode is null && serial is null) problems.Add((FrontPageField.Barcode, "Enter the barcode or the serial number printed under it."));
        if (barcode is not null && !SerialPattern().IsMatch(barcode)) problems.Add((FrontPageField.Barcode, "Use 4 to 30 letters, digits or hyphens."));
        if (serial is not null && !SerialPattern().IsMatch(serial)) problems.Add((FrontPageField.SerialNumber, "Use 4 to 30 letters, digits or hyphens."));
        if (barcode is not null && serial is not null && barcode != serial)
            problems.Add((FrontPageField.SerialNumber, "The serial number differs from the barcode. Check both against the image."));

        if (roll is null) problems.Add((FrontPageField.RollNumber, "Enter the roll number in figures."));
        else if (!RollPattern().IsMatch(roll)) problems.Add((FrontPageField.RollNumber, "The roll number has 4 to 12 digits."));
        if (Get(FrontPageField.RollNumberInWords) is { } words && roll is not null)
        {
            var spoken = NumberWords.ToDigits(words);
            if (spoken is null) problems.Add((FrontPageField.RollNumberInWords, "These words could not be understood as a number. Correct them or clear the box."));
            else if (spoken != roll) problems.Add((FrontPageField.RollNumberInWords, $"In words this is {spoken}, but the figures are {roll}."));
        }

        if (Get(FrontPageField.ExamDate) is { } dateText)
        {
            var date = ParseDate(dateText);
            if (date is null) problems.Add((FrontPageField.ExamDate, "Enter a date such as 15/06/2026."));
            // A future date is usually a misread year, but it is not refused: PBTE has given no rule on it, so a person confirms it.
            else if (date > today && confirmed?.Contains(FrontPageField.ExamDate) != true)
                problems.Add((FrontPageField.ExamDate, $"This date is after today. {ConfirmHint}"));
            else if (date.Value.Year < 2000) problems.Add((FrontPageField.ExamDate, "Check the year of the examination date."));
        }
        if (Get(FrontPageField.PaperType) is { } paper && paper is not ("A" or "B")) problems.Add((FrontPageField.PaperType, "The paper is A or B."));
        if (Get(FrontPageField.SubjectCode) is { Length: > 30 }) problems.Add((FrontPageField.SubjectCode, "Use at most 30 characters."));
        if (Get(FrontPageField.CandidateName) is { Length: > 150 }) problems.Add((FrontPageField.CandidateName, "Use at most 150 characters."));
        foreach (var signature in new[] { FrontPageField.CandidateSignature, FrontPageField.SuperintendentSignature })
            if (Get(signature) is { } s && !Signatures.Contains(s)) problems.Add((signature, "Choose Present or Not found."));
        return problems;
    }

    /// <summary>The fields found on the image, from the reader's result. Missing details stay empty.</summary>
    public static List<FrontPageFieldValue> FromReading(AnswerBookReading reading)
    {
        var cover = reading.Cover.Where(f => f.Field != CoverField.BarcodeSerial).GroupBy(f => f.Field).ToDictionary(g => g.Key, g => g.First());
        var fields = Serial(reading.Barcode);
        foreach (var (field, source) in Map)
            fields.Add(cover.TryGetValue(source, out var read) ? Make(field, read.Value, read.Confidence, read.Evidence)
                : Make(field, null, 0, "This detail could not be found on the image."));
        var name = reading.CandidateName;
        fields.Add(name is { HasNameRow: true }
            ? Make(FrontPageField.CandidateName, name.Value, name.Confidence, name.Evidence)
            : Make(FrontPageField.CandidateName, null, 0, (name?.Evidence is { } why ? why + " " : "") + "Type the name only from an official record."));
        return [.. fields.OrderBy(f => f.Field)];
    }

    /// <summary>
    /// The barcode and the serial printed under it carry the same number. A decoded barcode has its own check digit, so it is trusted;
    /// the printed digits are small and OCR often misreads them. When they disagree or the digits cannot be read, the serial is filled
    /// from the barcode and marked unclear, so a person compares it with the image before saving. Without a decoded barcode the
    /// serial is only what OCR read.
    /// </summary>
    private static List<FrontPageFieldValue> Serial(BarcodeReading barcode)
    {
        if (barcode.Format is null || barcode.Value is null)
            return
            [
                Make(FrontPageField.Barcode, null, 0, "No barcode could be decoded on the front page. Type it from the image."),
                Make(FrontPageField.SerialNumber, barcode.Printed, Math.Min(barcode.PrintedConfidence, 0.7),
                    barcode.Printed is null ? "The number printed under the barcode could not be read." : "Read by OCR from the number printed under the barcode; the barcode itself could not be decoded.")
            ];
        var agree = barcode.Printed is { } printed && Comparable(printed).Contains(Comparable(barcode.Value), StringComparison.Ordinal);
        return
        [
            Make(FrontPageField.Barcode, barcode.Value, Math.Max(barcode.Confidence, 0.9),
                agree ? barcode.Evidence : $"Decoded from the barcode ({barcode.Format}), which carries its own check digit."),
            agree
                ? Make(FrontPageField.SerialNumber, barcode.Value, 0.99, "The number printed under the barcode was read and matches the barcode.")
                : Make(FrontPageField.SerialNumber, barcode.Value, 0.6, barcode.Printed is null
                    ? $"Taken from the barcode ({barcode.Value}): the number printed under it could not be read. Check it against the image."
                    : $"Taken from the barcode ({barcode.Value}): the number printed under it was read as \"{barcode.Printed}\". Check it against the image.")
        ];
    }

    private static string Comparable(string value) => new([.. value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant)]);

    public static List<FrontPageFieldValue> Unread(string reason) =>
        [.. Enum.GetValues<FrontPageField>().Select(f => Make(f, null, 0, reason))];

    private static readonly (FrontPageField, CoverField)[] Map =
    [
        (FrontPageField.RollNumber, CoverField.RollNumber), (FrontPageField.RollNumberInWords, CoverField.RollNumberInWords),
        (FrontPageField.ExaminationName, CoverField.ExaminationName), (FrontPageField.ExamDate, CoverField.ExamDate),
        (FrontPageField.SubjectName, CoverField.SubjectName), (FrontPageField.SubjectCode, CoverField.SubjectCode),
        (FrontPageField.Technology, CoverField.Technology), (FrontPageField.PaperType, CoverField.PaperType),
        (FrontPageField.CandidateSignature, CoverField.CandidateSignature), (FrontPageField.SuperintendentSignature, CoverField.SuperintendentSignature)
    ];

    private static FrontPageFieldValue Make(FrontPageField field, string? value, double confidence, string? evidence)
    {
        var text = Normalize(field, value);
        text = text is { Length: > 300 } ? text[..300] : text;
        var sure = text is null ? 0 : Math.Clamp(Math.Round(confidence, 4), 0, 1);
        return new FrontPageFieldValue
        {
            Field = field, ExtractedValue = text, Confidence = sure, State = StateOf(text, sure), Value = text,
            Evidence = evidence is { Length: > 500 } ? evidence[..500] : evidence
        };
    }
}

internal sealed class FrontPageHandlers(IApplicationDbContext db, IDocumentStorage storage, IAnswerBookReader reader, AuditService audit, ICurrentUser currentUser,
    TimeProvider clock, ILogger<FrontPageHandlers> logger) :
    IRequestHandler<GetFrontPagesQuery, PagedResult<FrontPageListItemDto>>, IRequestHandler<GetFrontPageQuery, FrontPageDto>,
    IRequestHandler<GetFrontPageImageQuery, StoredImageDto>, IRequestHandler<GetFrontPageSummaryQuery, FrontPageSummaryDto>,
    IRequestHandler<UploadFrontPageCommand, FrontPageDto>, IRequestHandler<SaveFrontPageCommand, FrontPageDto>, IRequestHandler<CancelFrontPageCommand>
{
    private static readonly TimeSpan ReadLimit = TimeSpan.FromMinutes(2);
    private static readonly FrontPageField[] KeyFields = [FrontPageField.Barcode, FrontPageField.SerialNumber, FrontPageField.RollNumber, FrontPageField.SubjectCode];
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PagedResult<FrontPageListItemDto>> Handle(GetFrontPagesQuery q, CancellationToken ct)
    {
        var scans = db.FrontPageScans.AsNoTracking();
        if (q.Status is { } status) scans = scans.Where(s => s.Status == status);
        if (q.Search?.Trim() is { Length: > 0 } search)
            scans = scans.Where(s => s.Number.Contains(search) || s.Fields.Any(f => KeyFields.Contains(f.Field) && f.Value != null && f.Value.Contains(search)));
        return scans.OrderByDescending(s => s.Id).Select(s => new FrontPageListItemDto(s.Id, s.Number, s.Status,
            s.Fields.Where(f => f.Field == FrontPageField.Barcode).Select(f => f.Value).FirstOrDefault(),
            s.Fields.Where(f => f.Field == FrontPageField.SerialNumber).Select(f => f.Value).FirstOrDefault(),
            s.Fields.Where(f => f.Field == FrontPageField.RollNumber).Select(f => f.Value).FirstOrDefault(),
            s.Fields.Where(f => f.Field == FrontPageField.SubjectCode).Select(f => f.Value).FirstOrDefault(),
            s.Status == FrontPageStatus.Review ? s.Fields.Count(f => f.State != FrontPageFieldState.Read && f.Field != FrontPageField.CandidateName) : 0,
            s.CreatedAt, db.Users.Where(u => u.Id == s.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            s.SavedAt, db.Users.Where(u => u.Id == s.SavedBy).Select(u => u.FullName).FirstOrDefault())).ToPagedResultAsync(q, ct);
    }

    public async Task<FrontPageDto> Handle(GetFrontPageQuery q, CancellationToken ct) => await DetailAsync(q.Id, ct);

    public async Task<StoredImageDto> Handle(GetFrontPageImageQuery q, CancellationToken ct)
    {
        var scan = await db.FrontPageScans.AsNoTracking().Where(s => s.Id == q.Id).Select(s => new { s.StorageKey, s.ContentType, s.FileName })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Front page");
        return new StoredImageDto(await storage.ReadAsync(scan.StorageKey, ct), scan.ContentType, scan.FileName);
    }

    public async Task<FrontPageSummaryDto> Handle(GetFrontPageSummaryQuery q, CancellationToken ct)
    {
        var today = Now.Date;
        return new FrontPageSummaryDto(
            await db.FrontPageScans.CountAsync(s => s.Status == FrontPageStatus.Review, ct),
            await db.FrontPageScans.CountAsync(s => s.Status == FrontPageStatus.Saved && s.SavedAt >= today, ct),
            await db.FrontPageScans.CountAsync(s => s.Status == FrontPageStatus.Saved, ct));
    }

    public async Task<FrontPageDto> Handle(UploadFrontPageCommand c, CancellationToken ct)
    {
        var file = c.File;
        if (file.Content.Length == 0) throw new BusinessRuleException("The file is empty.");
        if (file.Content.Length > FrontPageRules.MaximumBytes) throw new BusinessRuleException("The image is larger than 15 MB. Scan it at 200 to 300 dpi and try again.");
        var info = reader.Inspect(file.Content);
        if (info.ContentType is not ("image/jpeg" or "image/png")) throw new BusinessRuleException("Upload a JPG, JPEG or PNG image of the front page.");

        var hash = Convert.ToHexString(SHA256.HashData(file.Content)).ToLowerInvariant();
        var same = await db.FrontPageScans.AsNoTracking().Where(s => s.Sha256 == hash && s.Status != FrontPageStatus.Cancelled)
            .Select(s => new { s.Number, s.Status }).FirstOrDefaultAsync(ct);
        if (same is not null)
            throw new ConflictException(same.Status == FrontPageStatus.Saved
                ? $"This image was already saved as {same.Number}." : $"This image is already open for review as {same.Number}. Open it from the list, or cancel it first.");

        var key = await storage.SaveAsync(file.Content, ct);
        var scan = new FrontPageScan
        {
            FileName = ScanUploads.CleanName(file.FileName), ContentType = info.ContentType, SizeBytes = file.Content.LongLength, Sha256 = hash, StorageKey = key
        };
        var watch = Stopwatch.StartNew();
        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limited.CancelAfter(ReadLimit);
            var reading = await reader.ReadAsync([new ScanPageSource(file.Content, info.ContentType, 1)], limited.Token, cover: 1);
            scan.Engine = reading.Engine.Length > 100 ? reading.Engine[..100] : reading.Engine;
            scan.Fields = FrontPageRules.FromReading(reading);
            if (reading.CoverSequence is null && scan.Fields.All(f => f.State == FrontPageFieldState.Missing))
                scan.ReadError = "This image does not look like a PBTE answer-book front page. Check the image, or type the details from it.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Reading a front page failed");
            scan.ReadError = ex is OperationCanceledException ? "Reading took too long. Scan the page again at 200 to 300 dpi, or type the details from the image."
                : "The image could not be read. Type the details from the image, or upload a clearer scan.";
            scan.Fields = FrontPageRules.Unread("Not read: reading the image failed.");
        }
        scan.ReadMilliseconds = (int)Math.Min(int.MaxValue, watch.ElapsedMilliseconds);

        db.FrontPageScans.Add(scan);
        try
        {
            await db.InTransactionAsync(async () =>
            {
                await db.SaveChangesAsync(ct);
                scan.Number = $"FP-{Now:yyyy}-{scan.Id:D5}";
                audit.Add(AuditActions.FrontPageUploaded, $"Scanned front page {scan.Number}.", entityType: nameof(FrontPageScan), entityId: scan.Id.ToString(),
                    details: new { scan.FileName, scan.SizeBytes, Found = scan.Fields.Count(f => f.State != FrontPageFieldState.Missing), scan.ReadError });
                await db.SaveChangesAsync(ct);
            }, ct);
        }
        catch
        {
            storage.Delete(key);
            throw;
        }
        return await DetailAsync(scan.Id, ct);
    }

    public async Task<FrontPageDto> Handle(SaveFrontPageCommand c, CancellationToken ct)
    {
        var scan = await LoadOpenAsync(c.Id, c.RowVersion, ct);
        var sent = c.Fields.ToDictionary(f => f.Field);
        var values = scan.Fields.ToDictionary(f => f.Field, f => FrontPageRules.Normalize(f.Field, sent.TryGetValue(f.Field, out var s) ? s.Value : f.Value));

        var problems = FrontPageRules.Check(values, DateOnly.FromDateTime(Now), c.Fields.Where(f => f.Checked).Select(f => f.Field).ToHashSet());
        foreach (var field in scan.Fields.Where(f => f.State == FrontPageFieldState.Unclear))
            if (values[field.Field] == field.ExtractedValue && !(sent.TryGetValue(field.Field, out var s) && s.Checked))
                problems.Add((field.Field, $"Read with {field.Confidence:P0} confidence. {FrontPageRules.ConfirmHint}"));
        if (c.StartChecking && values[FrontPageField.SubjectCode] is null)
            problems.Add((FrontPageField.SubjectCode, "Enter the subject code: the answers are checked against the question paper of this subject."));
        if (problems.Count > 0)
            throw new ValidationException(problems.Select(p => new ValidationFailure(p.Field.ToString(), p.Message)));

        var (barcode, serial, roll, subject) = (values[FrontPageField.Barcode], values[FrontPageField.SerialNumber], values[FrontPageField.RollNumber], values[FrontPageField.SubjectCode]);
        var saved = db.FrontPageScans.Where(s => s.Status == FrontPageStatus.Saved && s.Id != scan.Id);
        if (barcode is not null && await saved.Where(s => s.Barcode == barcode).Select(s => s.Number).FirstOrDefaultAsync(ct) is { } byBarcode)
            throw new ConflictException($"Answer book {barcode} was already saved as {byBarcode}. The same answer book cannot be saved twice.");
        if (serial is not null && await saved.Where(s => s.SerialNumber == serial).Select(s => s.Number).FirstOrDefaultAsync(ct) is { } bySerial)
            throw new ConflictException($"Serial number {serial} was already saved as {bySerial}. The same answer book cannot be saved twice.");
        if (!c.SameRollAndSubjectAccepted && subject is not null
            && await saved.Where(s => s.RollNumber == roll && s.SubjectCode == subject).Select(s => s.Number).FirstOrDefaultAsync(ct) is { } byRoll)
            throw new ConflictException($"Roll number {roll} already has a saved front page for {subject} ({byRoll}). If this is a different examination, tick Different examination and save again.");

        foreach (var field in scan.Fields)
        {
            field.Value = values[field.Field];
            field.Corrected = field.Value != field.ExtractedValue;
            field.Checked = sent.TryGetValue(field.Field, out var s) && s.Checked && !field.Corrected;
        }
        try
        {
            // The details first, then the status: once a front page is saved, the database locks its details.
            await db.InTransactionAsync(async () =>
            {
                await db.SaveChangesAsync(ct);
                (scan.Barcode, scan.SerialNumber, scan.RollNumber, scan.SubjectCode) = (barcode, serial, roll, subject);
                (scan.Status, scan.SavedAt, scan.SavedBy, scan.SameRollAndSubjectAccepted) = (FrontPageStatus.Saved, Now, currentUser.UserId, c.SameRollAndSubjectAccepted);
                audit.Add(AuditActions.FrontPageSaved, $"Saved front page {scan.Number} (roll number {roll}).", entityType: nameof(FrontPageScan), entityId: scan.Id.ToString(),
                    details: new { barcode, serial, roll, subject, Corrected = scan.Fields.Where(f => f.Corrected).Select(f => f.Field.ToString()) });
                await db.SaveChangesAsync(ct);
                if (c.StartChecking) await Checking.CheckingStart.CreateAsync(db, audit, scan, values, ct);
            }, ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            throw new ConflictException("Another front page with this barcode or serial number was saved just now. Reload and check.");
        }
        return await DetailAsync(scan.Id, ct);
    }

    public async Task Handle(CancelFrontPageCommand c, CancellationToken ct)
    {
        var scan = await LoadOpenAsync(c.Id, c.RowVersion, ct);
        (scan.Status, scan.CancelledAt, scan.CancelledBy, scan.CancelReason) = (FrontPageStatus.Cancelled, Now, currentUser.UserId, c.Reason.NullIfBlankText());
        audit.Add(AuditActions.FrontPageCancelled, $"Cancelled front page {scan.Number}.", entityType: nameof(FrontPageScan), entityId: scan.Id.ToString(),
            details: new { scan.CancelReason });
        await db.SaveChangesAsync(ct);
    }

    private async Task<FrontPageScan> LoadOpenAsync(int id, byte[] rowVersion, CancellationToken ct)
    {
        var scan = await db.FrontPageScans.Include(s => s.Fields).FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Front page");
        if (scan.Status != FrontPageStatus.Review)
            throw new BusinessRuleException(scan.Status == FrontPageStatus.Saved ? $"{scan.Number} is saved and can no longer be changed." : $"{scan.Number} was cancelled.");
        if (!scan.RowVersion.SequenceEqual(rowVersion)) throw new ConflictException("This front page was changed by someone else. Reload and try again.");
        return scan;
    }

    private async Task<FrontPageDto> DetailAsync(int id, CancellationToken ct)
    {
        var canChange = currentUser.Permissions.Contains(Permissions.FrontPagesScan) || currentUser.Permissions.Contains(Permissions.CheckingUpload);
        return await db.FrontPageScans.AsNoTracking().Where(s => s.Id == id).Select(s => new FrontPageDto(s.Id, s.Number, s.Status, s.FileName, s.ContentType,
            s.SizeBytes, s.Engine, s.ReadError, s.ReadMilliseconds,
            s.Fields.OrderBy(f => f.Field).Select(f => new FrontPageFieldDto(f.Field, f.ExtractedValue, f.Confidence, f.State, f.Evidence, f.Value, f.Corrected, f.Checked)).ToList(),
            s.SameRollAndSubjectAccepted, s.CreatedAt, db.Users.Where(u => u.Id == s.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            s.SavedAt, db.Users.Where(u => u.Id == s.SavedBy).Select(u => u.FullName).FirstOrDefault(),
            s.CancelledAt, db.Users.Where(u => u.Id == s.CancelledBy).Select(u => u.FullName).FirstOrDefault(), s.CancelReason,
            canChange && s.Status == FrontPageStatus.Review, s.RowVersion)).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Front page");
    }
}

internal static class FrontPageText
{
    public static string? NullIfBlankText(this string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
