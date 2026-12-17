using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Candidates;

public sealed record OfficialRollNumberDto(int Id, string RollNumber, string RegistrationNumber, string CandidateName, string? FatherName,
    string Technology, bool IsRegistered);
/// <summary>Nothing is saved when there are errors.</summary>
public sealed record ImportResultDto(int Added, int Updated, int Unchanged, IReadOnlyList<string> Errors);
public sealed record BulkRegistrationResultDto(int Registered, IReadOnlyList<string> Skipped);

public sealed record GetOfficialRollNumbersQuery(int ExaminationId, string? Search = null, bool? IsRegistered = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<OfficialRollNumberDto>>, IPagedQuery;
public sealed record ImportOfficialRollNumbersCommand(int ExaminationId, string Csv) : IRequest<ImportResultDto>;
public sealed record RemoveOfficialRollNumberCommand(int Id) : IRequest;
/// <summary>Registers everyone on the official list who is not registered yet, creating missing candidate records.</summary>
public sealed record RegisterFromOfficialListCommand(int ExaminationId) : IRequest<BulkRegistrationResultDto>;

internal sealed class GetOfficialRollNumbersValidator : AbstractValidator<GetOfficialRollNumbersQuery>
{
    public GetOfficialRollNumbersValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); }
}
internal sealed class ImportOfficialRollNumbersValidator : AbstractValidator<ImportOfficialRollNumbersCommand>
{
    public ImportOfficialRollNumbersValidator() => RuleFor(c => c.Csv).NotEmpty().WithMessage("The file is empty.");
}

internal sealed class OfficialRollNumberHandlers(IApplicationDbContext db, AuditService audit) :
    IRequestHandler<GetOfficialRollNumbersQuery, PagedResult<OfficialRollNumberDto>>,
    IRequestHandler<ImportOfficialRollNumbersCommand, ImportResultDto>, IRequestHandler<RemoveOfficialRollNumberCommand>,
    IRequestHandler<RegisterFromOfficialListCommand, BulkRegistrationResultDto>
{
    private const int MaximumMessages = 50;
    private static readonly string[] Columns = ["RollNumber", "RegistrationNumber", "CandidateName", "FatherName", "TechnologyCode"];

    public Task<PagedResult<OfficialRollNumberDto>> Handle(GetOfficialRollNumbersQuery q, CancellationToken ct)
    {
        var rows = db.OfficialRollNumbers.AsNoTracking().Where(o => o.ExaminationId == q.ExaminationId);
        if (q.Search?.Trim() is { Length: > 0 } search)
            rows = rows.Where(o => o.RollNumber.StartsWith(search) || o.RegistrationNumber.Contains(search) || o.CandidateName.Contains(search));
        if (q.IsRegistered is { } registered)
            rows = rows.Where(o => registered == db.ExamRegistrations.Any(r =>
                r.ExaminationId == o.ExaminationId && r.RollNumber == o.RollNumber && r.Status == RegistrationStatus.Registered));
        return rows.OrderBy(o => o.RollNumber.Length).ThenBy(o => o.RollNumber).Select(o => new OfficialRollNumberDto(
            o.Id, o.RollNumber, o.RegistrationNumber, o.CandidateName, o.FatherName, o.Technology.Name,
            db.ExamRegistrations.Any(r => r.ExaminationId == o.ExaminationId && r.RollNumber == o.RollNumber && r.Status == RegistrationStatus.Registered)))
            .ToPagedResultAsync(q, ct);
    }

    public async Task<ImportResultDto> Handle(ImportOfficialRollNumbersCommand c, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(c.ExaminationId, ct);
        examination.EnsurePlanning();
        var lines = CsvReader.Parse(c.Csv);
        List<string> header = lines.Count == 0 ? [] : [.. lines[0].Fields.Select(f => f.Trim())];
        var index = Columns.Select(name => header.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase))).ToArray();
        if (index.Where((position, i) => position < 0 && Columns[i] != "FatherName").Any())
            throw new BusinessRuleException($"The first line must contain the column names {string.Join(", ", Columns)}.");

        var technologies = (await db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id)
            .Select(s => new { s.Technology.Code, s.TechnologyId }).Distinct().ToListAsync(ct))
            .ToDictionary(t => t.Code, t => t.TechnologyId, StringComparer.OrdinalIgnoreCase);
        var byRoll = (await db.OfficialRollNumbers.Where(o => o.ExaminationId == examination.Id).ToListAsync(ct))
            .ToDictionary(o => o.RollNumber, StringComparer.OrdinalIgnoreCase);
        var registeredRolls = (await db.ExamRegistrations.Where(r => r.ExaminationId == examination.Id && r.Status == RegistrationStatus.Registered)
            .Select(r => r.RollNumber).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int added = 0, updated = 0, unchanged = 0;
        foreach (var (line, fields) in lines.Skip(1))
        {
            string Field(int column) => index[column] >= 0 && index[column] < fields.Count ? fields[index[column]].Trim() : "";
            string roll = Field(0).ToUpperInvariant(), number = Field(1).ToUpperInvariant(), name = Field(2);
            var father = Field(3).NullIfBlank();
            var problem =
                roll.Length is 0 or > 20 || !roll.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '/') ? "the roll number is missing or invalid"
                : number.Length is 0 or > 30 ? "the registration number is missing or too long"
                : name.Length is 0 or > 150 || father?.Length > 150 ? "a name is missing or too long"
                : !technologies.ContainsKey(Field(4)) ? $"technology code \"{Field(4)}\" is not part of this examination"
                : !seen.Add(roll) ? $"roll number {roll} appears twice"
                : null;
            if (problem is not null) { errors.Add($"Line {line}: {problem}."); continue; }

            var technologyId = technologies[Field(4)];
            if (!byRoll.TryGetValue(roll, out var row))
            {
                row = new OfficialRollNumber
                {
                    ExaminationId = examination.Id, RollNumber = roll, RegistrationNumber = number, CandidateName = name,
                    FatherName = father, TechnologyId = technologyId
                };
                byRoll.Add(roll, row);
                db.OfficialRollNumbers.Add(row);
                added++;
            }
            else if (row.RegistrationNumber == number && row.CandidateName == name && row.FatherName == father && row.TechnologyId == technologyId)
                unchanged++;
            else if (registeredRolls.Contains(roll))
                errors.Add($"Line {line}: roll number {roll} is already registered, so its official details cannot change.");
            else
            {
                (row.RegistrationNumber, row.CandidateName, row.FatherName, row.TechnologyId) = (number, name, father, technologyId);
                updated++;
            }
        }
        errors.AddRange(byRoll.Values.GroupBy(o => o.RegistrationNumber, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
            .Select(g => $"Registration number {g.Key} has more than one roll number: {string.Join(", ", g.Select(o => o.RollNumber))}."));
        if (lines.Count < 2) errors.Add("The file has no rows below the column names.");
        // Nothing has been saved yet, so returning here leaves the list untouched.
        if (errors.Count > 0) return new ImportResultDto(0, 0, 0, Shorten(errors));

        if (added + updated > 0)
        {
            audit.AddFor(examination, AuditActions.RegistrationListImported, $"Imported the official roll number list of {examination.Code}.", new { added, updated, unchanged });
            await db.SaveChangesAsync(ct);
        }
        return new ImportResultDto(added, updated, unchanged, []);
    }

    public async Task Handle(RemoveOfficialRollNumberCommand c, CancellationToken ct)
    {
        var row = await db.OfficialRollNumbers.Include(o => o.Examination).FirstOrDefaultAsync(o => o.Id == c.Id, ct) ?? throw new NotFoundException("Official roll number");
        row.Examination.EnsurePlanning();
        if (await db.ExamRegistrations.AnyAsync(r => r.ExaminationId == row.ExaminationId && r.RollNumber == row.RollNumber && r.Status == RegistrationStatus.Registered, ct))
            throw new BusinessRuleException("This roll number is registered. Cancel the registration first.");
        db.OfficialRollNumbers.Remove(row);
        audit.AddFor(row.Examination, AuditActions.RegistrationListEntryRemoved, $"Removed roll number {row.RollNumber} from the official list of {row.Examination.Code}.",
            new { row.RollNumber, row.RegistrationNumber });
        await db.SaveChangesAsync(ct);
    }

    public async Task<BulkRegistrationResultDto> Handle(RegisterFromOfficialListCommand c, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(c.ExaminationId, ct);
        if (!examination.IsRegistrationOpen) throw new BusinessRuleException($"Registration for {examination.Code} is closed.");

        var subjects = (await db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id).Select(s => new { s.Id, s.TechnologyId }).ToListAsync(ct))
            .ToLookup(s => s.TechnologyId, s => s.Id);
        // A cancelled registration is left alone: registering that candidate again is a deliberate, individual step.
        var rows = await db.OfficialRollNumbers.AsNoTracking().Where(o => o.ExaminationId == examination.Id
            && !db.ExamRegistrations.Any(r => r.ExaminationId == examination.Id && (r.RollNumber == o.RollNumber || r.Candidate.RegistrationNumber == o.RegistrationNumber)))
            .OrderBy(o => o.Id).ToListAsync(ct);
        var candidates = (await db.Candidates.Where(x => db.OfficialRollNumbers.Any(o => o.ExaminationId == examination.Id && o.RegistrationNumber == x.RegistrationNumber))
            .ToListAsync(ct)).ToDictionary(x => x.RegistrationNumber, StringComparer.OrdinalIgnoreCase);

        var skipped = new List<string>();
        var registered = 0;
        foreach (var row in rows)
        {
            if (!candidates.TryGetValue(row.RegistrationNumber, out var candidate))
                candidate = new Candidate
                {
                    RegistrationNumber = row.RegistrationNumber, FullName = row.CandidateName, FatherName = row.FatherName, TechnologyId = row.TechnologyId
                };
            var problem = !candidate.IsActive ? $"{row.RollNumber}: the candidate is inactive."
                : !subjects[row.TechnologyId].Any() ? $"{row.RollNumber}: the examination has no subjects for this technology."
                : row.FindMismatch(candidate);
            if (problem is not null) { skipped.Add(problem); continue; }
            db.ExamRegistrations.Add(new ExamRegistration
            {
                ExaminationId = examination.Id, Candidate = candidate, TechnologyId = row.TechnologyId, RollNumber = row.RollNumber,
                Subjects = [.. subjects[row.TechnologyId].Select(id => new RegistrationSubject { ExaminationSubjectId = id })]
            });
            registered++;
        }
        if (registered > 0)
        {
            audit.AddFor(examination, AuditActions.RegistrationBulkCreated, $"Registered {registered} candidates for {examination.Code} from the official list.",
                new { registered, skipped = skipped.Count });
            await db.SaveChangesAsync(ct);
        }
        return new BulkRegistrationResultDto(registered, Shorten(skipped));
    }

    private static IReadOnlyList<string> Shorten(List<string> messages) =>
        messages.Count <= MaximumMessages ? messages : [.. messages.Take(MaximumMessages), $"…and {messages.Count - MaximumMessages} more."];
}
