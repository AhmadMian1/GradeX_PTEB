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
    string Technology, string? Centre, IReadOnlyList<string> SubjectCodes, bool IsRegistered);
public enum ImportRowStatus { Added, Updated, Unchanged, Failed }
public sealed record ImportRowDto(int Line, string RollNumber, string RegistrationNumber, string CandidateName, string? FatherName, string TechnologyCode,
    string? Centre, string? SubjectCodes, ImportRowStatus Status, string? Problem);
/// <summary>
/// Saved is false when there were failed rows and only a complete file was accepted. Rows lists every line, so failed ones
/// can be corrected and imported again.
/// </summary>
public sealed record ImportResultDto(int Added, int Updated, int Unchanged, int Failed, bool Saved, IReadOnlyList<string> Errors, IReadOnlyList<ImportRowDto> Rows);
public sealed record BulkRegistrationResultDto(int Registered, int SubjectsAdded, IReadOnlyList<string> Skipped);

public sealed record GetOfficialRollNumbersQuery(int ExaminationId, string? Search = null, bool? IsRegistered = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<OfficialRollNumberDto>>, IPagedQuery;
/// <summary>Reads a CSV or Excel file. With ValidOnly the correct rows are saved even when others fail; otherwise nothing is saved unless every row is correct.</summary>
public sealed record ImportOfficialRollNumbersCommand(int ExaminationId, byte[] Content, bool ValidOnly = false) : IRequest<ImportResultDto>;
public sealed record RemoveOfficialRollNumberCommand(int Id) : IRequest;
/// <summary>Registers everyone on the official list who is not registered yet, creating missing candidate records.
/// AddMissingSubjects also gives registered candidates the subjects added to the examination since.</summary>
public sealed record RegisterFromOfficialListCommand(int ExaminationId, bool AddMissingSubjects = false) : IRequest<BulkRegistrationResultDto>;

internal sealed class GetOfficialRollNumbersValidator : AbstractValidator<GetOfficialRollNumbersQuery>
{
    public GetOfficialRollNumbersValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); }
}
internal sealed class ImportOfficialRollNumbersValidator : AbstractValidator<ImportOfficialRollNumbersCommand>
{
    public ImportOfficialRollNumbersValidator() => RuleFor(c => c.Content).NotEmpty().WithMessage("The file is empty.");
}

/// <summary>The official list decides who may sit, where and for which subjects.</summary>
public static class OfficialEntry
{
    public static List<string> ParseCodes(string? text) =>
        [.. (text ?? "").Split([';', ',', '|'], StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim().ToUpperInvariant()).Where(c => c.Length > 0).Distinct()];

    /// <summary>Why this candidate cannot sit the examination as listed, or null.</summary>
    public static string? FindCentreProblem(Examination examination, OfficialRollNumber row) =>
        examination.Centres.Count == 0 || row.Centre is not null && examination.Centres.Contains(row.Centre, StringComparer.OrdinalIgnoreCase) ? null
            : $"{row.RollNumber} sits at {row.Centre ?? "no centre"}, which is not one of the centres of {examination.Code}.";
}

internal sealed class OfficialRollNumberHandlers(IApplicationDbContext db, AuditService audit, ITableReader tables) :
    IRequestHandler<GetOfficialRollNumbersQuery, PagedResult<OfficialRollNumberDto>>,
    IRequestHandler<ImportOfficialRollNumbersCommand, ImportResultDto>, IRequestHandler<RemoveOfficialRollNumberCommand>,
    IRequestHandler<RegisterFromOfficialListCommand, BulkRegistrationResultDto>
{
    private const int MaximumMessages = 50, MaximumRows = 10_000;
    private static readonly string[] Columns = ["RollNumber", "RegistrationNumber", "CandidateName", "FatherName", "TechnologyCode", "Centre", "SubjectCodes"];
    private static readonly HashSet<string> Optional = ["FatherName", "Centre", "SubjectCodes"];

    public Task<PagedResult<OfficialRollNumberDto>> Handle(GetOfficialRollNumbersQuery q, CancellationToken ct)
    {
        var rows = db.OfficialRollNumbers.AsNoTracking().Where(o => o.ExaminationId == q.ExaminationId);
        if (q.Search?.Trim() is { Length: > 0 } search)
            rows = rows.Where(o => o.RollNumber.StartsWith(search) || o.RegistrationNumber.Contains(search) || o.CandidateName.Contains(search));
        if (q.IsRegistered is { } registered)
            rows = rows.Where(o => registered == db.ExamRegistrations.Any(r =>
                r.ExaminationId == o.ExaminationId && r.RollNumber == o.RollNumber && r.Status == RegistrationStatus.Registered));
        return rows.OrderBy(o => o.RollNumber.Length).ThenBy(o => o.RollNumber).Select(o => new OfficialRollNumberDto(
            o.Id, o.RollNumber, o.RegistrationNumber, o.CandidateName, o.FatherName, o.Technology.Name, o.Centre, o.SubjectCodes,
            db.ExamRegistrations.Any(r => r.ExaminationId == o.ExaminationId && r.RollNumber == o.RollNumber && r.Status == RegistrationStatus.Registered)))
            .ToPagedResultAsync(q, ct);
    }

    public async Task<ImportResultDto> Handle(ImportOfficialRollNumbersCommand c, CancellationToken ct)
    {
        var examination = await db.LoadExaminationAsync(c.ExaminationId, ct);
        examination.EnsurePlanning();
        var lines = tables.Read(c.Content);
        List<string> header = lines.Count == 0 ? [] : [.. lines[0].Fields.Select(f => f.Trim().Replace(" ", ""))];
        var index = Columns.Select(name => header.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase))).ToArray();
        if (index.Where((position, i) => position < 0 && !Optional.Contains(Columns[i])).Any())
            throw new BusinessRuleException($"The first row must contain the column names {string.Join(", ", Columns.Where(x => !Optional.Contains(x)))}, and optionally {string.Join(", ", Optional)}.");
        if (lines.Count - 1 > MaximumRows) throw new BusinessRuleException($"The file has {lines.Count - 1} rows. Split it into files of at most {MaximumRows}.");

        var offered = await db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id)
            .Select(s => new { s.TechnologyId, Technology = s.Technology.Code, Subject = s.Subject.Code }).ToListAsync(ct);
        var technologies = offered.DistinctBy(t => t.TechnologyId).ToDictionary(t => t.Technology, t => t.TechnologyId, StringComparer.OrdinalIgnoreCase);
        var existing = (await db.OfficialRollNumbers.Where(o => o.ExaminationId == examination.Id).ToListAsync(ct)).ToDictionary(o => o.RollNumber, StringComparer.OrdinalIgnoreCase);
        var registeredRolls = (await db.ExamRegistrations.Where(r => r.ExaminationId == examination.Id && r.Status == RegistrationStatus.Registered)
            .Select(r => r.RollNumber).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var results = new List<ImportRowDto>();
        var pending = new List<(ImportRowDto Row, OfficialRollNumber Entry, bool IsNew)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (line, fields) in lines.Skip(1))
        {
            string Field(int column) => index[column] >= 0 && index[column] < fields.Count ? fields[index[column]].Trim() : "";
            string roll = Field(0).ToUpperInvariant(), number = Field(1).ToUpperInvariant(), name = Field(2), technologyCode = Field(4);
            string? father = Field(3).NullIfBlank(), centre = Field(5).NullIfBlank();
            var codes = OfficialEntry.ParseCodes(Field(6));
            var technologyId = technologies.GetValueOrDefault(technologyCode);
            var problem =
                roll.Length is 0 or > 20 || !roll.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '/') ? "The roll number is missing or invalid."
                : number.Length is 0 or > 30 ? "The registration number is missing or too long."
                : name.Length is 0 or > 150 || father?.Length > 150 ? "A name is missing or too long."
                : technologyId == 0 ? $"Technology code \"{technologyCode}\" is not part of this examination."
                : centre?.Length > 150 ? "The centre name is too long."
                : examination.Centres.Count > 0 && (centre is null || !examination.Centres.Contains(centre, StringComparer.OrdinalIgnoreCase)) ? $"Centre \"{centre}\" is not one of the examination's centres."
                : codes.FirstOrDefault(code => !offered.Any(o => o.TechnologyId == technologyId && o.Subject.Equals(code, StringComparison.OrdinalIgnoreCase))) is { } wrong
                    ? $"Subject {wrong} is not examined for {technologyCode}."
                : !seen.Add(roll) ? $"Roll number {roll} appears twice in the file."
                : null;
            var row = new ImportRowDto(line, roll, number, name, father, technologyCode, centre, codes.Count == 0 ? null : string.Join("; ", codes), ImportRowStatus.Failed, problem);
            if (problem is not null) { results.Add(row); continue; }

            if (!existing.TryGetValue(roll, out var entry))
            {
                entry = new OfficialRollNumber { ExaminationId = examination.Id, RollNumber = roll, RegistrationNumber = number, CandidateName = name, TechnologyId = technologyId };
                (entry.FatherName, entry.Centre, entry.SubjectCodes) = (father, centre, codes);
                pending.Add((row with { Status = ImportRowStatus.Added }, entry, true));
            }
            else if (entry.RegistrationNumber == number && entry.CandidateName == name && entry.FatherName == father && entry.TechnologyId == technologyId
                && entry.Centre == centre && entry.SubjectCodes.SequenceEqual(codes))
                pending.Add((row with { Status = ImportRowStatus.Unchanged }, entry, false));
            else if (registeredRolls.Contains(roll))
                results.Add(row with { Problem = $"Roll number {roll} is already registered, so its official details cannot change." });
            else pending.Add((row with { Status = ImportRowStatus.Updated }, entry, false));
        }

        // A registration number belongs to one candidate, who has one roll number.
        var finalNumbers = existing.Values.Where(o => pending.All(p => !p.Entry.RollNumber.Equals(o.RollNumber, StringComparison.OrdinalIgnoreCase)))
            .Select(o => (o.RegistrationNumber, o.RollNumber, Line: 0)).Concat(pending.Select(p => (p.Row.RegistrationNumber, p.Row.RollNumber, p.Row.Line)));
        var clashes = finalNumbers.GroupBy(x => x.RegistrationNumber, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
            .SelectMany(g => g.Where(x => x.Line > 0).Select(x => (x.Line, Message: $"Registration number {g.Key} has more than one roll number: {string.Join(", ", g.Select(y => y.RollNumber))}."))).ToList();
        foreach (var (line, message) in clashes)
        {
            var index2 = pending.FindIndex(p => p.Row.Line == line);
            results.Add(pending[index2].Row with { Status = ImportRowStatus.Failed, Problem = message });
            pending.RemoveAt(index2);
        }
        results.AddRange(pending.Select(p => p.Row));
        results.Sort((a, b) => a.Line.CompareTo(b.Line));

        var failed = results.Count(r => r.Status == ImportRowStatus.Failed);
        var errors = results.Where(r => r.Problem is not null).Select(r => $"Line {r.Line}: {r.Problem}").ToList();
        if (lines.Count < 2) errors.Add("The file has no rows below the column names.");
        int Count(ImportRowStatus status) => results.Count(r => r.Status == status);
        if (lines.Count < 2 || failed > 0 && !c.ValidOnly)
            return new ImportResultDto(Count(ImportRowStatus.Added), Count(ImportRowStatus.Updated), Count(ImportRowStatus.Unchanged), failed, false, Shorten(errors), results);

        foreach (var (row, entry, isNew) in pending)
        {
            if (isNew) db.OfficialRollNumbers.Add(entry);
            else if (row.Status == ImportRowStatus.Updated)
                (entry.RegistrationNumber, entry.CandidateName, entry.FatherName, entry.TechnologyId, entry.Centre, entry.SubjectCodes) =
                    (row.RegistrationNumber, row.CandidateName, row.FatherName, technologies[row.TechnologyCode], row.Centre, OfficialEntry.ParseCodes(row.SubjectCodes));
        }
        if (Count(ImportRowStatus.Added) + Count(ImportRowStatus.Updated) > 0)
        {
            audit.AddFor(examination, AuditActions.RegistrationListImported, $"Imported the official roll number list of {examination.Code}.",
                new { added = Count(ImportRowStatus.Added), updated = Count(ImportRowStatus.Updated), unchanged = Count(ImportRowStatus.Unchanged), failed });
            await db.SaveChangesAsync(ct);
        }
        return new ImportResultDto(Count(ImportRowStatus.Added), Count(ImportRowStatus.Updated), Count(ImportRowStatus.Unchanged), failed, true, Shorten(errors), results);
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

        var subjects = (await db.ExaminationSubjects.Where(s => s.ExaminationId == examination.Id).Select(s => new { s.Id, s.TechnologyId, s.Subject.Code }).ToListAsync(ct))
            .ToLookup(s => s.TechnologyId);
        List<int> EnteredSubjects(OfficialRollNumber row) => [.. subjects[row.TechnologyId].Where(s => row.IsEnteredFor(s.Code)).Select(s => s.Id)];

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
            var entered = EnteredSubjects(row);
            var problem = !candidate.IsActive ? $"{row.RollNumber}: the candidate is inactive."
                : entered.Count == 0 ? $"{row.RollNumber}: the examination has none of the candidate's subjects."
                : OfficialEntry.FindCentreProblem(examination, row) ?? row.FindMismatch(candidate);
            if (problem is not null) { skipped.Add(problem); continue; }
            db.ExamRegistrations.Add(new ExamRegistration
            {
                ExaminationId = examination.Id, Candidate = candidate, TechnologyId = row.TechnologyId, RollNumber = row.RollNumber,
                Subjects = [.. entered.Select(id => new RegistrationSubject { ExaminationSubjectId = id })]
            });
            registered++;
        }

        var subjectsAdded = 0;
        if (c.AddMissingSubjects)
        {
            var official = (await db.OfficialRollNumbers.AsNoTracking().Where(o => o.ExaminationId == examination.Id).ToListAsync(ct)).ToDictionary(o => o.RollNumber, StringComparer.OrdinalIgnoreCase);
            foreach (var registration in await db.ExamRegistrations.Include(r => r.Subjects).Where(r => r.ExaminationId == examination.Id && r.Status == RegistrationStatus.Registered).ToListAsync(ct))
            {
                if (!official.TryGetValue(registration.RollNumber, out var row)) continue;
                foreach (var id in EnteredSubjects(row).Where(id => registration.Subjects.All(s => s.ExaminationSubjectId != id)))
                {
                    registration.Subjects.Add(new RegistrationSubject { ExaminationSubjectId = id });
                    subjectsAdded++;
                }
            }
        }
        if (registered + subjectsAdded > 0)
        {
            audit.AddFor(examination, AuditActions.RegistrationBulkCreated, $"Registered {registered} candidates for {examination.Code} from the official list.",
                new { registered, subjectsAdded, skipped = skipped.Count });
            await db.SaveChangesAsync(ct);
        }
        return new BulkRegistrationResultDto(registered, subjectsAdded, Shorten(skipped));
    }

    private static IReadOnlyList<string> Shorten(List<string> messages) =>
        messages.Count <= MaximumMessages ? messages : [.. messages.Take(MaximumMessages), $"…and {messages.Count - MaximumMessages} more."];
}
