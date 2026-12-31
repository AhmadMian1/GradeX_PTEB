using GradeX.Application.Features.Users;
using System.Security.Cryptography;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Approvals;
using GradeX.Application.Features.Papers;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.PaperUploads;

public sealed record PaperUploadListItemDto(int Id, string FileName, long SizeBytes, int PageCount, PaperUploadStatus Status, string? Subject, string? PaperType,
    DateTime CreatedAt, string? UploadedBy, int? PaperId);
/// <summary>NeedsReview: read with low confidence or missing, and not yet confirmed by a person. Issue: the value cannot be saved as it is.
/// EnteredByPerson: typed from the paper, never read. Note: what saving adds to the official records.</summary>
public sealed record PaperUploadFieldDto(PaperField Field, string? Value, string? ExtractedValue, decimal? Confidence, int? Page, string? Evidence,
    bool IsConfirmed, bool IsOptional, bool NeedsReview, string? Issue, bool EnteredByPerson, string? Note);
/// <summary>Outcome says what saving the examination will do. IsComplete means it can be saved now.</summary>
public sealed record PaperUploadDto(int Id, string FileName, string ContentType, long SizeBytes, int PageCount, PaperUploadStatus Status, string? Error,
    DateTime CreatedAt, string? UploadedBy, DateTime? VerifiedAt, string? VerifiedBy, int? ExaminationId, int? PaperId, int? PaperVersionId,
    IReadOnlyList<PaperUploadFieldDto> Fields, string? Outcome, bool IsComplete, byte[] RowVersion);
public sealed record ExtractionRunDto(int Id, ExtractionStatus Status, string? Engine, decimal? MeanConfidence, DateTime RequestedAt, string? RequestedBy, DateTime? CompletedAt, string? Error);
public sealed record PaperFieldChangeDto(int Id, PaperField Field, PaperFieldChangeType Type, string? OldValue, string? NewValue, decimal? Confidence, string? UserName, DateTime OccurredAt);
public sealed record PaperUploadHistoryDto(IReadOnlyList<ExtractionRunDto> Runs, IReadOnlyList<PaperFieldChangeDto> Changes);
public sealed record StoredFileDto(byte[] Content, string ContentType, string FileName);
public sealed record VerifiedPaperDto(int ExaminationId, int PaperId, int PaperVersionId);

public sealed record GetPaperUploadsQuery(string? Search = null, PaperUploadStatus? Status = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<PaperUploadListItemDto>>, IPagedQuery;
public sealed record GetPaperUploadQuery(int Id) : IRequest<PaperUploadDto>;
public sealed record GetPaperUploadHistoryQuery(int Id) : IRequest<PaperUploadHistoryDto>;
public sealed record GetPaperUploadPageQuery(int Id, int Page) : IRequest<byte[]>;
public sealed record DownloadPaperUploadQuery(int Id) : IRequest<StoredFileDto>;

/// <summary>Stores the original and queues it for reading. PaperId names an existing paper this file belongs to.</summary>
public sealed record UploadPaperCommand(string FileName, byte[] Content, int? PaperId) : IRequest<int>;
/// <summary>Reads the file again. Values a person entered or confirmed are kept.</summary>
public sealed record ReadPaperAgainCommand(int Id) : IRequest;
public sealed record FieldInput(PaperField Field, string? Value, bool IsConfirmed);
/// <summary>Saves the form as a draft, however incomplete.</summary>
public sealed record SavePaperFieldsCommand(int Id, IReadOnlyList<FieldInput> Fields, byte[] RowVersion) : IRequest;
/// <summary>Turns the reviewed form into an examination, its subject and a draft paper version.</summary>
public sealed record VerifyPaperUploadCommand(int Id, byte[] RowVersion) : IRequest<VerifiedPaperDto>;
public sealed record DiscardPaperUploadCommand(int Id) : IRequest;

internal sealed class GetPaperUploadsValidator : AbstractValidator<GetPaperUploadsQuery>
{
    public GetPaperUploadsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class UploadPaperValidator : AbstractValidator<UploadPaperCommand>
{
    public const int MaximumBytes = 20 * 1024 * 1024;
    public UploadPaperValidator()
    {
        RuleFor(c => c.Content).NotEmpty().WithMessage("The file is empty.");
        RuleFor(c => c.Content).Must(x => x.Length <= MaximumBytes).When(c => c.Content is not null).WithMessage("The file is larger than 20 MB.");
    }
}
internal sealed class SavePaperFieldsValidator : AbstractValidator<SavePaperFieldsCommand>
{
    public SavePaperFieldsValidator()
    {
        RuleFor(c => c.Fields).NotNull();
        RuleForEach(c => c.Fields).ChildRules(f => { f.RuleFor(x => x.Field).IsInEnum(); f.RuleFor(x => x.Value).MaximumLength(4000); });
        RuleFor(c => c.Fields).Must(f => f.Select(x => x.Field).Distinct().Count() == f.Count).When(c => c.Fields is not null).WithMessage("A field was sent twice.");
    }
}

internal sealed class PaperUploadQueries(IApplicationDbContext db, PaperFormChecker checker, IDocumentStorage storage, IDocumentInspector inspector, AuditService audit) :
    IRequestHandler<GetPaperUploadsQuery, PagedResult<PaperUploadListItemDto>>, IRequestHandler<GetPaperUploadQuery, PaperUploadDto>,
    IRequestHandler<GetPaperUploadHistoryQuery, PaperUploadHistoryDto>, IRequestHandler<GetPaperUploadPageQuery, byte[]>, IRequestHandler<DownloadPaperUploadQuery, StoredFileDto>
{
    public Task<PagedResult<PaperUploadListItemDto>> Handle(GetPaperUploadsQuery q, CancellationToken ct)
    {
        var uploads = db.PaperUploads.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            uploads = uploads.Where(u => u.FileName.Contains(search) || u.Fields.Any(f => f.Value!.Contains(search)
                && (f.Field == PaperField.SubjectName || f.Field == PaperField.SubjectCode || f.Field == PaperField.ExaminationName)));
        uploads = q.Status is { } status ? uploads.Where(u => u.Status == status) : uploads.Where(u => u.Status != PaperUploadStatus.Discarded);
        return uploads.OrderByDescending(u => u.Id).Select(u => new PaperUploadListItemDto(u.Id, u.FileName, u.SizeBytes, u.PageCount, u.Status,
            u.Fields.Where(f => f.Field == PaperField.SubjectName).Select(f => f.Value).FirstOrDefault(),
            u.Fields.Where(f => f.Field == PaperField.PaperType).Select(f => f.Value).FirstOrDefault(),
            u.CreatedAt, db.Users.Where(x => x.Id == u.CreatedBy).Select(x => x.FullName).FirstOrDefault(), u.PaperId)).ToPagedResultAsync(q, ct);
    }

    public async Task<PaperUploadDto> Handle(GetPaperUploadQuery q, CancellationToken ct)
    {
        var u = await db.PaperUploads.AsNoTracking().Include(x => x.Fields).Include(x => x.Paper).FirstOrDefaultAsync(x => x.Id == q.Id, ct) ?? throw new NotFoundException("Uploaded paper");
        var names = await db.Users.Where(x => x.Id == u.CreatedBy || x.Id == u.VerifiedBy).ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
        // Checked only while it can change: later edits to official records do not reopen a verified form.
        var form = u.CanEdit ? await checker.CheckAsync(u.Fields.ToDictionary(f => f.Field, f => f.Value), u.PaperId, ct) : null;
        var fields = u.Fields.OrderBy(f => f.Field).Select(f =>
        {
            var optional = PaperFormChecker.IsOptional(f.Field);
            return new PaperUploadFieldDto(f.Field, f.Value, f.ExtractedValue, f.Confidence, f.Page, f.Evidence, f.IsConfirmed, optional,
                form is not null && f.NeedsReview && !(optional && f.Value is null), form?.Issues.GetValueOrDefault(f.Field),
                PaperFormChecker.EnteredByPerson(f.Field), form?.Notes.GetValueOrDefault(f.Field));
        }).ToList();
        var outcome = form switch
        {
            null => null,
            { Draft: not null } => $"This becomes the original of {form.Paper!.Title}, version {form.Draft.VersionNumber}, in {form.Examination!.Code}.",
            { Examination: not null } => $"This adds a paper to the existing examination {form.Examination.Code}.",
            _ => "This creates a new examination and opens its registration."
        } + (form is { Notes.Count: > 0 } ? " The new session, technology or subject you entered is added to the official records." : "");
        var versionId = u.Status == PaperUploadStatus.Verified
            ? await db.PaperVersions.Where(v => v.SourceUploadId == u.Id).OrderByDescending(v => v.VersionNumber).Select(v => (int?)v.Id).FirstOrDefaultAsync(ct) : null;
        return new PaperUploadDto(u.Id, u.FileName, u.ContentType, u.SizeBytes, u.PageCount, u.Status, u.Error, u.CreatedAt, names.GetValueOrDefault(u.CreatedBy ?? 0),
            u.VerifiedAt, names.GetValueOrDefault(u.VerifiedBy ?? 0), u.Paper?.ExaminationId, u.PaperId, versionId, fields, outcome,
            form is { Issues.Count: 0 } && fields.All(f => !f.NeedsReview), u.RowVersion);
    }

    public async Task<PaperUploadHistoryDto> Handle(GetPaperUploadHistoryQuery q, CancellationToken ct)
    {
        if (!await db.PaperUploads.AnyAsync(u => u.Id == q.Id, ct)) throw new NotFoundException("Uploaded paper");
        var runs = await db.PaperExtractions.AsNoTracking().Where(e => e.PaperUploadId == q.Id).OrderByDescending(e => e.Id).Select(e => new ExtractionRunDto(e.Id, e.Status, e.Engine,
            e.MeanConfidence, e.RequestedAt, db.Users.Where(u => u.Id == e.RequestedBy).Select(u => u.FullName).FirstOrDefault(), e.CompletedAt, e.Error)).ToListAsync(ct);
        var changes = await db.PaperFieldChanges.AsNoTracking().Where(c => c.PaperUploadId == q.Id).OrderByDescending(c => c.Id).Take(500).Select(c => new PaperFieldChangeDto(c.Id, c.Field, c.Type,
            c.OldValue, c.NewValue, c.Confidence, db.Users.Where(u => u.Id == c.UserId).Select(u => u.FullName).FirstOrDefault(), c.OccurredAt)).ToListAsync(ct);
        return new PaperUploadHistoryDto(runs, changes);
    }

    public async Task<byte[]> Handle(GetPaperUploadPageQuery q, CancellationToken ct)
    {
        var upload = await LoadFileAsync(q.Id, ct);
        if (q.Page < 1 || q.Page > upload.PageCount) throw new NotFoundException("Page");
        return inspector.RenderPage(await storage.ReadAsync(upload.StorageKey, ct), upload.ContentType, q.Page);
    }

    public async Task<StoredFileDto> Handle(DownloadPaperUploadQuery q, CancellationToken ct)
    {
        var upload = await LoadFileAsync(q.Id, ct);
        var content = await storage.ReadAsync(upload.StorageKey, ct);
        audit.AddFor(upload, AuditActions.PaperOriginalOpened, $"Downloaded the original question paper {upload.FileName}.");
        await db.SaveChangesAsync(ct);
        return new StoredFileDto(content, upload.ContentType, upload.FileName);
    }

    private async Task<PaperUpload> LoadFileAsync(int id, CancellationToken ct) =>
        await db.PaperUploads.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id && u.Status != PaperUploadStatus.Discarded, ct) ?? throw new NotFoundException("Uploaded paper");
}

internal sealed class PaperUploadCommands(IApplicationDbContext db, PaperFormChecker checker, IDocumentStorage storage, IDocumentInspector inspector, IExtractionQueue queue,
    ApprovalWorkflow workflow, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<UploadPaperCommand, int>, IRequestHandler<ReadPaperAgainCommand>, IRequestHandler<SavePaperFieldsCommand>,
    IRequestHandler<VerifyPaperUploadCommand, VerifiedPaperDto>, IRequestHandler<DiscardPaperUploadCommand>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<int> Handle(UploadPaperCommand c, CancellationToken ct)
    {
        var info = inspector.Inspect(c.Content);
        if (c.PaperId is { } paperId)
        {
            var paper = await db.Papers.Include(p => p.Examination).Include(p => p.Versions).FirstOrDefaultAsync(p => p.Id == paperId, ct) ?? throw new NotFoundException("Paper");
            paper.Examination.EnsurePlanning();
            if (paper.Versions.MaxBy(v => v.VersionNumber)!.Status != DocumentStatus.Draft) throw new BusinessRuleException("Start a new version of this paper before uploading a changed original.");
        }
        var hash = Convert.ToHexString(SHA256.HashData(c.Content));
        if (await db.PaperUploads.Where(u => u.Sha256 == hash && u.Status != PaperUploadStatus.Discarded).Select(u => u.FileName).FirstOrDefaultAsync(ct) is { } same)
            throw new ConflictException($"This file has already been uploaded as {same}.");

        var name = Path.GetFileName(c.FileName.Replace('\\', '/')).Trim();
        if (name.Length == 0) name = "question-paper";
        if (name.Length > 200) name = name[^200..];
        var key = await storage.SaveAsync(c.Content, ct);
        try
        {
            var upload = new PaperUpload
            {
                FileName = name, ContentType = info.ContentType, SizeBytes = c.Content.LongLength, PageCount = info.PageCount, Sha256 = hash, StorageKey = key, PaperId = c.PaperId,
                Extractions = [new PaperExtraction { RequestedAt = Now, RequestedBy = currentUser.UserId }]
            };
            db.PaperUploads.Add(upload);
            await db.SaveNewAsync(audit, upload, AuditActions.PaperUploaded, $"Uploaded the question paper {name}.", new { info.PageCount, upload.SizeBytes, upload.Sha256 }, ct);
            queue.Notify();
            return upload.Id;
        }
        catch { storage.Delete(key); throw; }
    }

    public async Task Handle(ReadPaperAgainCommand c, CancellationToken ct)
    {
        var upload = await LoadEditableAsync(c.Id, ct);
        (upload.Status, upload.Error) = (PaperUploadStatus.Queued, null);
        upload.Extractions.Add(new PaperExtraction { RequestedAt = Now, RequestedBy = currentUser.UserId });
        await db.SaveChangesAsync(ct);
        queue.Notify();
    }

    public async Task Handle(SavePaperFieldsCommand c, CancellationToken ct)
    {
        var upload = await LoadEditableAsync(c.Id, ct);
        upload.EnsureUnchanged(c.RowVersion);
        // Official spelling replaces variants such as "MATH 113", as long as both mean the same record.
        var form = await checker.CheckAsync(c.Fields.ToDictionary(f => f.Field, f => f.Value), upload.PaperId, ct);
        var changed = new List<string>();
        foreach (var input in c.Fields)
        {
            var value = PaperFormNames.Official(input.Field, input.Value.NullIfBlank(), form);
            var field = upload.Fields.FirstOrDefault(f => f.Field == input.Field);
            if (field is null) upload.Fields.Add(field = new PaperUploadField { Field = input.Field });
            var edited = field.Value != value;
            if (!edited && field.IsConfirmed == (input.IsConfirmed && value is not null)) continue;
            if (edited || input.IsConfirmed)
                upload.Changes.Add(new PaperFieldChange
                {
                    Field = input.Field, Type = edited ? PaperFieldChangeType.Edited : PaperFieldChangeType.Confirmed, OldValue = field.Value, NewValue = value,
                    UserId = currentUser.RequireUserId(), OccurredAt = Now
                });
            // Typing a value is itself a confirmation.
            (field.Value, field.IsConfirmed) = (value, value is not null && (edited || input.IsConfirmed));
            changed.Add(input.Field.ToString());
        }
        if (changed.Count == 0) return;
        upload.FieldsUpdatedAt = Now;
        audit.AddFor(upload, AuditActions.PaperFieldsSaved, $"Saved examination details read from {upload.FileName}.", new { changed });
        await db.SaveChangesAsync(ct);
    }

    public async Task<VerifiedPaperDto> Handle(VerifyPaperUploadCommand c, CancellationToken ct)
    {
        var upload = await LoadEditableAsync(c.Id, ct);
        upload.EnsureUnchanged(c.RowVersion);
        var form = await checker.CheckAsync(upload.Fields.ToDictionary(f => f.Field, f => f.Value), upload.PaperId, ct);
        if (form.Issues.Count > 0) throw new BusinessRuleException($"{PaperFormNames.Label(form.Issues.Keys.Min())}: {form.Issues[form.Issues.Keys.Min()]}");
        if (upload.Fields.OrderBy(f => f.Field).FirstOrDefault(f => f.NeedsReview && !(PaperFormChecker.IsOptional(f.Field) && f.Value is null)) is { } unsure)
            throw new BusinessRuleException($"{PaperFormNames.Label(unsure.Field)} was read with low confidence. Compare it with the paper and confirm it first.");

        PaperVersion version = null!;
        await db.InTransactionAsync(async () =>
        {
            await AddNewRecordsAsync(form, upload, ct);
            var examination = form.Examination ?? await CreateExaminationAsync(form, ct);
            examination.Programme ??= form.Programme;
            if (examination.Board is null) (examination.Board, examination.Centres) = (form.Board, form.Centres);
            if (form.ExamDate < examination.StartDate) examination.StartDate = form.ExamDate;
            if (form.ExamDate > examination.EndDate) examination.EndDate = form.ExamDate;
            var subjects = await db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id && s.SubjectId == form.Subject!.Id).ToListAsync(ct);
            if (subjects.All(s => s.TechnologyId != form.Technology!.Id))
                // A subject shared by several technologies keeps the same marks throughout one examination.
                db.ExaminationSubjects.Add(new ExaminationSubject
                {
                    ExaminationId = examination.Id, TechnologyId = form.Technology!.Id, SubjectId = form.Subject!.Id,
                    MaximumMarks = subjects.FirstOrDefault()?.MaximumMarks ?? form.Subject.MaximumMarks, PassingMarks = subjects.FirstOrDefault()?.PassingMarks ?? form.Subject.PassingMarks
                });
            await db.SaveChangesAsync(ct);

            var paper = form.Paper;
            version = form.Draft ?? new PaperVersion { VersionNumber = 1 };
            if (paper is null)
            {
                paper = new Paper { ExaminationId = examination.Id, SubjectId = form.Subject!.Id, Title = $"{form.Subject.Name}, Paper {form.PaperType}", PaperType = form.PaperType, Versions = [version] };
                db.Papers.Add(paper);
            }
            (paper.ExamDate, paper.StartTime) = (form.ExamDate, form.StartTime ?? paper.StartTime);
            if (paper.Versions.All(v => v.Status != DocumentStatus.Approved)) paper.DurationMinutes = form.DurationMinutes;
            (version.TotalMarks, version.DurationMinutes, version.Instructions) = (form.TotalMarks, form.DurationMinutes, form.Instructions);
            (version.SourceUpload, version.StructureConfirmedAt, version.StructureConfirmedBy) = (upload, null, null);
            await PaperSlots.EnsureFreeAsync(db, paper, examination, ct);

            // Everyone who worked on the details is a maker of this version, so none of them can approve it.
            workflow.Record(version, form.Draft is null ? DocumentEventType.Created : DocumentEventType.Edited, $"Verified the details of {upload.FileName} and attached it as the original");
            foreach (var userId in upload.Changes.Select(x => x.UserId).Append(upload.CreatedBy).OfType<int>().Distinct().Where(id => id != currentUser.UserId))
                workflow.Record(version, DocumentEventType.Edited, $"Worked on the details read from {upload.FileName}", userId: userId);

            (upload.Status, upload.Paper, upload.VerifiedAt, upload.VerifiedBy) = (PaperUploadStatus.Verified, paper, Now, currentUser.RequireUserId());
            await db.SaveChangesAsync(ct);
            if (form.Examination is null) audit.AddFor(examination, AuditActions.ExaminationCreated, $"Created examination {examination.Code} from {upload.FileName}.");
            audit.AddFor(upload, AuditActions.PaperUploadVerified, $"Verified {upload.FileName} as the original of {paper.Title} in {examination.Code}.",
                new { corrected = upload.Fields.Where(f => f.ExtractedValue != f.Value).Select(f => f.Field.ToString()) });
            await db.SaveChangesAsync(ct);
        }, ct);
        return new VerifiedPaperDto(version.Paper.ExaminationId, version.PaperId, version.Id);
    }

    /// <summary>Adds the session, technology and subject a person entered that the official records do not have yet.</summary>
    private async Task AddNewRecordsAsync(CheckedForm form, PaperUpload upload, CancellationToken ct)
    {
        bool newSession = PaperFormChecker.IsNew(form.Session), newTechnology = PaperFormChecker.IsNew(form.Technology), newSubject = PaperFormChecker.IsNew(form.Subject);
        if (newSession) db.AcademicSessions.Add(form.Session!);
        if (newTechnology) db.Technologies.Add(form.Technology!);
        if (newSubject) db.Subjects.Add(form.Subject!);
        if (form.LinksSubjectToTechnology) form.Subject!.Technologies.Add(new TechnologySubject { Subject = form.Subject, Technology = form.Technology! });
        if (!newSession && !newTechnology && !newSubject && !form.LinksSubjectToTechnology) return;
        await db.SaveChangesAsync(ct);

        var from = $"from the question paper {upload.FileName}";
        if (newSession) audit.AddFor(form.Session!, AuditActions.AcademicSessionCreated, $"Created session {form.Session!.Name} {from}.",
            new { form.Session.StartDate, form.Session.EndDate });
        if (newTechnology) audit.AddFor(form.Technology!, AuditActions.TechnologyCreated, $"Created technology {form.Technology!.Name} ({form.Technology.Code}) {from}.");
        if (newSubject) audit.AddFor(form.Subject!, AuditActions.SubjectCreated, $"Created subject {form.Subject!.Code} {form.Subject.Name} {from}.",
            new { form.Subject.MaximumMarks, form.Subject.PassingMarks, technologyIds = new[] { form.Technology!.Id } });
        else if (form.LinksSubjectToTechnology) audit.AddFor(form.Subject!, AuditActions.SubjectUpdated, $"Added {form.Subject!.Code} to the subjects of {form.Technology!.Name} {from}.",
            new { technologyId = form.Technology.Id });
        await db.SaveChangesAsync(ct);
    }

    private async Task<Examination> CreateExaminationAsync(CheckedForm form, CancellationToken ct)
    {
        var prefix = $"EX{form.ExamDate.Year}-";
        var used = await db.Examinations.Where(e => e.Code.StartsWith(prefix)).Select(e => e.Code).ToListAsync(ct);
        var next = used.Select(code => int.TryParse(code[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty().Max() + 1;
        var examination = new Examination
        {
            Code = $"{prefix}{next:000}", Name = form.Name, AcademicSessionId = form.Session!.Id, StartDate = form.ExamDate, EndDate = form.ExamDate,
            Programme = form.Programme, Board = form.Board, Centres = form.Centres, Status = ExaminationStatus.Scheduled, IsRegistrationOpen = true
        };
        db.Examinations.Add(examination);
        await db.SaveChangesAsync(ct);
        return examination;
    }

    public async Task Handle(DiscardPaperUploadCommand c, CancellationToken ct)
    {
        var upload = await LoadEditableAsync(c.Id, ct);
        upload.Status = PaperUploadStatus.Discarded;
        audit.AddFor(upload, AuditActions.PaperUploadDiscarded, $"Discarded the uploaded file {upload.FileName}.");
        await db.SaveChangesAsync(ct);
        storage.Delete(upload.StorageKey);
    }

    private async Task<PaperUpload> LoadEditableAsync(int id, CancellationToken ct)
    {
        var upload = await db.PaperUploads.Include(u => u.Fields).Include(u => u.Changes).FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("Uploaded paper");
        return upload.CanEdit ? upload : throw new BusinessRuleException(upload.Status switch
        {
            PaperUploadStatus.Verified => "These details are already verified. Change them on the examination or paper instead.",
            PaperUploadStatus.Discarded => "This file was discarded.",
            _ => "This file is still being read. Wait a moment."
        });
    }
}

internal static class PaperFormNames
{
    public static string Label(PaperField field) => field switch
    {
        PaperField.ExaminationName => "Examination name", PaperField.ExamDate => "Date", PaperField.StartTime => "Start time", PaperField.Programme => "Programme or level",
        PaperField.Board => "Board or region", PaperField.Technology => "Technology or trade", PaperField.SubjectName => "Subject name", PaperField.SubjectCode => "Subject code",
        PaperField.PaperType => "Paper", PaperField.TotalMarks => "Total marks", PaperField.Centres => "Examination centres",
        PaperField.PassingMarks => "Passing marks", PaperField.Duration => "Duration", _ => field.ToString()
    };

    public static string? Official(PaperField field, string? value, CheckedForm form) => value is null ? null : field switch
    {
        PaperField.Session => form.Session?.Name ?? value,
        PaperField.Technology => form.Technology?.Name ?? value,
        PaperField.SubjectCode => form.Subject?.Code ?? value,
        PaperField.SubjectName when form.Subject is { } s && PaperFormChecker.Same(s.Name, value) => s.Name,
        PaperField.PaperType => form.PaperType.Length > 0 ? form.PaperType : value,
        PaperField.Centres => form.Issues.ContainsKey(PaperField.Centres) && form.Centres.Count == 0 ? value : PaperFormChecker.DescribeCentres(form.Centres),
        _ => value
    };
}
