using GradeX.Application.Common;
using GradeX.Domain.Auditing;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Scanning;

public sealed record ScanningKpisDto(int TotalBatches, int OpenBatches, int BooksUploaded, int Processing, int Verified, int PendingVerification, int BarcodeFailed,
    int PageExceptions, int OnHold, int ReadyForAi, int Approved, int Rejected, int PagesReceived, int PagesWritten, int PagesBlank, int PagesUnaccounted);
public sealed record ScanActivityDto(long Id, DateTime OccurredAt, string? Actor, string Action, string Description, string? EntityType, string? EntityId);
public sealed record ScanningDashboardDto(ScanningKpisDto Kpis, IReadOnlyList<StatusCountDto> ByStatus, IReadOnlyList<ScanActivityDto> RecentActivity);

/// <summary>Figures for the scanning dashboard. Dates filter by upload time, inclusive.</summary>
public sealed record GetScanningDashboardQuery(int? ExaminationId = null, int? BatchId = null, DateOnly? From = null, DateOnly? To = null) : IRequest<ScanningDashboardDto>;

internal sealed class ScanningDashboardHandler(IApplicationDbContext db) : IRequestHandler<GetScanningDashboardQuery, ScanningDashboardDto>
{
    private static readonly string[] Actions =
    [
        AuditActions.BatchCreated, AuditActions.BatchOpened, AuditActions.BatchClosed, AuditActions.AnswerBookUploaded, AuditActions.AnswerBookProcessed,
        AuditActions.AnswerBookProcessingFailed, AuditActions.AnswerBookBarcodeEntered, AuditActions.AnswerBookCoverCorrected, AuditActions.AnswerBookPageClassified,
        AuditActions.AnswerBookExceptionResolved, AuditActions.AnswerBookApproved, AuditActions.AnswerBookRejected, AuditActions.AnswerBookReturned,
        AuditActions.AnswerBookHandedOver, AuditActions.BarcodeInventoryImported
    ];
    private static readonly AnswerBookStatus[] Pending =
    [
        AnswerBookStatus.BarcodeVerificationPending, AnswerBookStatus.BarcodeVerified, AnswerBookStatus.CoverVerificationPending,
        AnswerBookStatus.CandidateVerificationPending, AnswerBookStatus.PageVerificationPending, AnswerBookStatus.ManualReview
    ];
    private static readonly ExceptionType[] PageTypes =
    [
        ExceptionType.DuplicatePage, ExceptionType.DamagedPage, ExceptionType.UnreadablePage, ExceptionType.RotatedPage, ExceptionType.UncertainPage,
        ExceptionType.PageOrder, ExceptionType.IncompleteBooklet
    ];

    public async Task<ScanningDashboardDto> Handle(GetScanningDashboardQuery q, CancellationToken ct)
    {
        var batches = db.ScanningBatches.AsNoTracking();
        var books = db.AnswerBooks.AsNoTracking();
        if (q.ExaminationId is { } examinationId) { batches = batches.Where(b => b.ExaminationId == examinationId); books = books.Where(b => b.ExaminationId == examinationId); }
        if (q.BatchId is { } batchId) { batches = batches.Where(b => b.Id == batchId); books = books.Where(b => b.BatchId == batchId); }
        if (q.From is { } from) books = books.Where(b => b.CreatedAt >= from.ToDateTime(TimeOnly.MinValue));
        if (q.To is { } to) books = books.Where(b => b.CreatedAt < to.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var byStatus = await books.GroupBy(b => b.Status).Select(g => new StatusCountDto(g.Key, g.Count())).ToListAsync(ct);
        int Count(params AnswerBookStatus[] statuses) => byStatus.Where(s => statuses.Contains(s.Status)).Sum(s => s.Count);
        var pages = await books.GroupBy(_ => 1).Select(g => new { Received = g.Sum(b => b.PageCount), Written = g.Sum(b => b.WrittenPages), Blank = g.Sum(b => b.BlankPages),
            Unaccounted = g.Sum(b => b.UnaccountedPages) }).FirstOrDefaultAsync(ct);
        var active = books.Where(b => b.Status != AnswerBookStatus.Rejected);
        var kpis = new ScanningKpisDto(
            await batches.CountAsync(ct), await batches.CountAsync(b => b.Status == BatchStatus.Open, ct), byStatus.Sum(s => s.Count),
            Count(AnswerBookStatus.Uploaded, AnswerBookStatus.Processing), Count(AnswerBookStatus.Verified, AnswerBookStatus.Approved, AnswerBookStatus.ReadyForEvaluation),
            Count(Pending), await active.CountAsync(b => b.ProcessedAt != null && b.BarcodeValidation != BarcodeValidation.Valid, ct),
            await active.CountAsync(b => b.Exceptions.Any(e => e.Status == ExceptionStatus.Open && PageTypes.Contains(e.Type)), ct),
            Count(AnswerBookStatus.Exception), Count(AnswerBookStatus.ReadyForEvaluation), Count(AnswerBookStatus.Approved), Count(AnswerBookStatus.Rejected),
            pages?.Received ?? 0, pages?.Written ?? 0, pages?.Blank ?? 0, pages?.Unaccounted ?? 0);

        var activity = db.AuditLogs.AsNoTracking().Where(a => Actions.Contains(a.Action));
        if (q.BatchId is { } batch)
        {
            var bookIds = await db.AnswerBooks.Where(b => b.BatchId == batch).Select(b => b.Id.ToString()).ToListAsync(ct);
            var key = batch.ToString();
            activity = activity.Where(a => (a.EntityType == nameof(ScanningBatch) && a.EntityId == key) || (a.EntityType == nameof(AnswerBook) && bookIds.Contains(a.EntityId!)));
        }
        var recent = await activity.OrderByDescending(a => a.Id).Take(15)
            .Select(a => new ScanActivityDto(a.Id, a.OccurredAt, a.ActorName, a.Action, a.Description, a.EntityType, a.EntityId)).ToListAsync(ct);
        return new ScanningDashboardDto(kpis, [.. byStatus.OrderBy(s => s.Status)], recent);
    }
}
