using System.Globalization;
using System.Text.RegularExpressions;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Scanning;

public sealed record BarcodeInventoryItemDto(int Id, int ExaminationId, string ExaminationCode, string Serial, string? Centre, BarcodeInventoryStatus Status,
    string? VoidReason, int? AnswerBookId, string? AnswerBookCode, DateTime CreatedAt);
public sealed record BarcodeInventorySummaryDto(int ExaminationId, string ExaminationCode, int Issued, int Used, int Voided);
public sealed record BarcodeImportRowDto(int Line, string? Serial, string? Error);
public sealed record BarcodeImportResultDto(int Added, int AlreadyListed, int Failed, IReadOnlyList<BarcodeImportRowDto> Problems);

public sealed record GetBarcodeInventoryQuery(int? ExaminationId = null, string? Search = null, BarcodeInventoryStatus? Status = null, bool? Used = null,
    int Page = 1, int PageSize = 10) : IRequest<PagedResult<BarcodeInventoryItemDto>>, IPagedQuery;
public sealed record GetBarcodeInventorySummaryQuery : IRequest<IReadOnlyList<BarcodeInventorySummaryDto>>;
/// <summary>A CSV or Excel list with a Serial column and an optional Centre column.</summary>
public sealed record ImportBarcodeListCommand(int ExaminationId, byte[] Content) : IRequest<BarcodeImportResultDto>;
/// <summary>Serials from First to Last, written with the prefix and padded to Width digits, e.g. PB 000001 to PB 000500.</summary>
public sealed record AddBarcodeRangeCommand(int ExaminationId, string? Prefix, long First, long Last, int Width, string? Centre) : IRequest<BarcodeImportResultDto>;
public sealed record VoidBarcodeCommand(int Id, string Reason) : IRequest;

internal sealed class GetBarcodeInventoryValidator : AbstractValidator<GetBarcodeInventoryQuery>
{
    public GetBarcodeInventoryValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(40); RuleFor(q => q.Status).IsInEnum(); }
}
internal sealed class ImportBarcodeListValidator : AbstractValidator<ImportBarcodeListCommand>
{
    public ImportBarcodeListValidator() => RuleFor(c => c.Content).NotEmpty().WithMessage("The file is empty.");
}
internal sealed class AddBarcodeRangeValidator : AbstractValidator<AddBarcodeRangeCommand>
{
    public const int MaximumRange = 50_000;
    public AddBarcodeRangeValidator()
    {
        RuleFor(c => c.Prefix).MaximumLength(20).Matches("^[A-Za-z0-9-]*$").WithMessage("Use letters, numbers and - only in the prefix.");
        RuleFor(c => c.First).GreaterThanOrEqualTo(0);
        RuleFor(c => c.Last).GreaterThanOrEqualTo(c => c.First).WithMessage("The last number must not be below the first.");
        RuleFor(c => c).Must(c => c.Last - c.First < MaximumRange).WithMessage($"Add at most {MaximumRange:N0} serial numbers at a time.");
        RuleFor(c => c.Width).InclusiveBetween(1, 18);
        RuleFor(c => c.Centre).MaximumLength(100);
    }
}
internal sealed class VoidBarcodeValidator : AbstractValidator<VoidBarcodeCommand>
{
    public VoidBarcodeValidator() => RuleFor(c => c.Reason).NotEmpty().MaximumLength(500);
}

internal sealed partial class BarcodeInventoryHandlers(IApplicationDbContext db, ITableReader tables, AuditService audit) :
    IRequestHandler<GetBarcodeInventoryQuery, PagedResult<BarcodeInventoryItemDto>>, IRequestHandler<GetBarcodeInventorySummaryQuery, IReadOnlyList<BarcodeInventorySummaryDto>>,
    IRequestHandler<ImportBarcodeListCommand, BarcodeImportResultDto>, IRequestHandler<AddBarcodeRangeCommand, BarcodeImportResultDto>, IRequestHandler<VoidBarcodeCommand>
{
    private const int MaximumRows = 50_000;

    public Task<PagedResult<BarcodeInventoryItemDto>> Handle(GetBarcodeInventoryQuery q, CancellationToken ct)
    {
        var items = db.BarcodeInventory.AsNoTracking();
        if (q.ExaminationId is { } examinationId) items = items.Where(i => i.ExaminationId == examinationId);
        if (BookletVerifier.NormalizeSerial(q.Search) is { } search) items = items.Where(i => i.Serial.Contains(search));
        if (q.Status is { } status) items = items.Where(i => i.Status == status);
        var used = db.AnswerBooks.Where(b => b.Status != AnswerBookStatus.Rejected);
        if (q.Used is { } isUsed) items = items.Where(i => used.Any(b => b.BarcodeInventoryId == i.Id) == isUsed);
        return items.OrderBy(i => i.Serial).Select(i => new BarcodeInventoryItemDto(i.Id, i.ExaminationId, i.Examination.Code, i.Serial, i.Centre, i.Status, i.VoidReason,
            used.Where(b => b.BarcodeInventoryId == i.Id).Select(b => (int?)b.Id).FirstOrDefault(),
            used.Where(b => b.BarcodeInventoryId == i.Id).Select(b => b.Code).FirstOrDefault(), i.CreatedAt)).ToPagedResultAsync(q, ct);
    }

    public async Task<IReadOnlyList<BarcodeInventorySummaryDto>> Handle(GetBarcodeInventorySummaryQuery q, CancellationToken ct)
    {
        var used = db.AnswerBooks.Where(b => b.Status != AnswerBookStatus.Rejected && b.BarcodeInventoryId != null).Select(b => b.BarcodeInventoryId!.Value);
        return await db.BarcodeInventory.AsNoTracking()
            .Select(i => new { i.ExaminationId, i.Examination.Code, Issued = i.Status == BarcodeInventoryStatus.Issued ? 1 : 0, Voided = i.Status == BarcodeInventoryStatus.Voided ? 1 : 0, Used = used.Contains(i.Id) ? 1 : 0 })
            .GroupBy(i => new { i.ExaminationId, i.Code })
            .OrderBy(g => g.Key.Code)
            .Select(g => new BarcodeInventorySummaryDto(g.Key.ExaminationId, g.Key.Code, g.Sum(i => i.Issued), g.Sum(i => i.Used), g.Sum(i => i.Voided)))
            .ToListAsync(ct);
    }

    public async Task<BarcodeImportResultDto> Handle(ImportBarcodeListCommand c, CancellationToken ct)
    {
        var examination = await LoadExaminationAsync(c.ExaminationId, ct);
        var rows = tables.Read(c.Content);
        if (rows.Count == 0) throw new BusinessRuleException("The file has no rows.");
        var header = rows[0].Fields.Select(f => f.Trim().ToLowerInvariant()).ToList();
        var serialColumn = header.FindIndex(h => h is "serial" or "serial number" or "barcode" or "answer book serial");
        var centreColumn = header.FindIndex(h => h is "centre" or "center");
        if (serialColumn < 0)
        {
            // Without a header, the first column holds the serials.
            if (!rows[0].Fields[0].Any(char.IsDigit)) throw new BusinessRuleException("The file needs a Serial column.");
            serialColumn = 0;
        }
        else rows.RemoveAt(0);
        if (rows.Count > MaximumRows) throw new BusinessRuleException($"Import at most {MaximumRows:N0} serial numbers at a time.");
        var entries = rows.Select(r => (r.Line, Serial: r.Fields.ElementAtOrDefault(serialColumn), Centre: centreColumn >= 0 ? r.Fields.ElementAtOrDefault(centreColumn) : null)).ToList();
        return await AddAsync(examination, entries, $"from a list of {rows.Count} rows", ct);
    }

    public async Task<BarcodeImportResultDto> Handle(AddBarcodeRangeCommand c, CancellationToken ct)
    {
        var examination = await LoadExaminationAsync(c.ExaminationId, ct);
        var prefix = (c.Prefix ?? "").Trim().ToUpperInvariant();
        var entries = new List<(int, string?, string?)>();
        for (var n = c.First; n <= c.Last; n++)
        {
            var digits = n.ToString(CultureInfo.InvariantCulture);
            if (digits.Length > c.Width) throw new BusinessRuleException($"{n} has more than {c.Width} digits.");
            entries.Add(((int)(n - c.First + 1), prefix + digits.PadLeft(c.Width, '0'), c.Centre));
        }
        return await AddAsync(examination, entries, $"as the range {entries[0].Item2} to {entries[^1].Item2}", ct);
    }

    private async Task<BarcodeImportResultDto> AddAsync(Examination examination, List<(int Line, string? Serial, string? Centre)> entries, string how, CancellationToken ct)
    {
        var problems = new List<BarcodeImportRowDto>();
        var valid = new List<(int Line, string Serial, string? Centre)>();
        foreach (var (line, raw, centre) in entries)
        {
            var serial = BookletVerifier.NormalizeSerial(raw);
            string? error = serial switch
            {
                null => "The serial number is empty.",
                { Length: > 40 } => "The serial number is longer than 40 characters.",
                _ when !SerialPattern().IsMatch(serial) => "Use letters, numbers and - only.",
                _ => null
            };
            var cleanCentre = centre.NullIfBlank();
            if (error is null && cleanCentre is not null && examination.Centres.Count > 0 && !examination.Centres.Contains(cleanCentre, StringComparer.OrdinalIgnoreCase))
                error = $"{cleanCentre} is not a centre of {examination.Code}.";
            if (error is null && valid.Any(v => v.Serial == serial)) error = "This serial number appears twice in the list.";
            if (error is not null) problems.Add(new BarcodeImportRowDto(line, serial ?? raw, error));
            else valid.Add((line, serial!, cleanCentre is null ? null : examination.Centres.FirstOrDefault(x => string.Equals(x, cleanCentre, StringComparison.OrdinalIgnoreCase)) ?? cleanCentre));
        }

        var serials = valid.Select(v => v.Serial).ToList();
        var existing = new Dictionary<string, int>();
        foreach (var chunk in serials.Chunk(2000))
            foreach (var item in await db.BarcodeInventory.AsNoTracking().Where(i => chunk.Contains(i.Serial)).Select(i => new { i.Serial, i.ExaminationId }).ToListAsync(ct))
                existing[item.Serial] = item.ExaminationId;
        int alreadyListed = 0, added = 0;
        foreach (var entry in valid)
        {
            if (existing.TryGetValue(entry.Serial, out var owner))
            {
                if (owner == examination.Id) alreadyListed++;
                else problems.Add(new BarcodeImportRowDto(entry.Line, entry.Serial, "This serial number was issued for another examination."));
                continue;
            }
            db.BarcodeInventory.Add(new BarcodeInventoryItem { ExaminationId = examination.Id, Serial = entry.Serial, Centre = entry.Centre, Status = BarcodeInventoryStatus.Issued });
            added++;
        }
        if (added > 0)
        {
            audit.AddFor(examination, AuditActions.BarcodeInventoryImported, $"Added {added} answer-book serial numbers to {examination.Code} {how}.",
                new { added, alreadyListed, failed = problems.Count });
            await db.SaveChangesAsync(ct);
        }
        return new BarcodeImportResultDto(added, alreadyListed, problems.Count, [.. problems.OrderBy(p => p.Line).Take(500)]);
    }

    public async Task Handle(VoidBarcodeCommand c, CancellationToken ct)
    {
        var item = await db.BarcodeInventory.FirstOrDefaultAsync(i => i.Id == c.Id, ct) ?? throw new NotFoundException("Serial number");
        if (item.Status == BarcodeInventoryStatus.Voided) return;
        if (await db.AnswerBooks.Where(b => b.BarcodeInventoryId == item.Id && b.Status != AnswerBookStatus.Rejected).Select(b => b.Code).FirstOrDefaultAsync(ct) is { } code)
            throw new BusinessRuleException($"{item.Serial} belongs to answer book {code}. Reject that book first if the serial is wrong.");
        (item.Status, item.VoidReason) = (BarcodeInventoryStatus.Voided, c.Reason.Trim());
        audit.AddFor(item, AuditActions.BarcodeVoided, $"Voided answer-book serial number {item.Serial}.", new { reason = item.VoidReason });
        await db.SaveChangesAsync(ct);
    }

    private async Task<Examination> LoadExaminationAsync(int id, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(id, ct);
        examination.EnsureNotFinished();
        return examination;
    }

    [GeneratedRegex("^[A-Z0-9-]+$")] private static partial Regex SerialPattern();
}
