using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Candidates;

public sealed record CandidateListItemDto(int Id, string RegistrationNumber, string FullName, string? FatherName, string Technology,
    bool IsActive, string? LatestRollNumber, string? LatestExamination);
public sealed record CandidateDetailDto(int Id, string RegistrationNumber, string FullName, string? FatherName, int TechnologyId, string Technology,
    bool IsActive, IReadOnlyList<RegistrationDetailDto> Registrations, byte[] RowVersion);

public sealed record GetCandidatesQuery(string? Search = null, int? TechnologyId = null, bool? IsActive = null,
    string SortBy = "fullName", bool Descending = false, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<CandidateListItemDto>>, IPagedQuery;
public sealed record GetCandidateQuery(int Id) : IRequest<CandidateDetailDto>;
public sealed record SaveCandidateCommand(int? Id, string RegistrationNumber, string FullName, string? FatherName, int TechnologyId,
    bool IsActive = true, byte[]? RowVersion = null) : IRequest<int>;

internal sealed class GetCandidatesValidator : AbstractValidator<GetCandidatesQuery>
{
    private static readonly string[] SortFields = ["fullName", "registrationNumber"];
    public GetCandidatesValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.SortBy).Must(s => SortFields.Contains(s)).WithMessage($"Sort by one of: {string.Join(", ", SortFields)}.");
    }
}
internal sealed class SaveCandidateValidator : AbstractValidator<SaveCandidateCommand>
{
    public SaveCandidateValidator()
    {
        RuleFor(c => c.RegistrationNumber).Code(30);
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.FatherName).MaximumLength(150);
    }
}

internal sealed class CandidateHandlers(IApplicationDbContext db, RegistrationReader reader, AuditService audit) :
    IRequestHandler<GetCandidatesQuery, PagedResult<CandidateListItemDto>>, IRequestHandler<GetCandidateQuery, CandidateDetailDto>,
    IRequestHandler<SaveCandidateCommand, int>
{
    public Task<PagedResult<CandidateListItemDto>> Handle(GetCandidatesQuery q, CancellationToken ct)
    {
        var candidates = db.Candidates.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            candidates = candidates.Where(c => c.FullName.Contains(search) || c.RegistrationNumber.Contains(search)
                || c.Registrations.Any(r => r.RollNumber.StartsWith(search)));
        if (q.TechnologyId is { } technologyId) candidates = candidates.Where(c => c.TechnologyId == technologyId);
        if (q.IsActive is { } active) candidates = candidates.Where(c => c.IsActive == active);
        var ordered = (q.SortBy, q.Descending) switch
        {
            ("registrationNumber", false) => candidates.OrderBy(c => c.RegistrationNumber),
            ("registrationNumber", true) => candidates.OrderByDescending(c => c.RegistrationNumber),
            (_, true) => candidates.OrderByDescending(c => c.FullName),
            _ => candidates.OrderBy(c => c.FullName)
        };
        return ordered.ThenBy(c => c.Id).Select(c => new CandidateListItemDto(
            c.Id, c.RegistrationNumber, c.FullName, c.FatherName, c.Technology.Name, c.IsActive,
            c.Registrations.OrderByDescending(r => r.Id).Select(r => r.RollNumber).FirstOrDefault(),
            c.Registrations.OrderByDescending(r => r.Id).Select(r => r.Examination.Code).FirstOrDefault())).ToPagedResultAsync(q, ct);
    }

    public async Task<CandidateDetailDto> Handle(GetCandidateQuery request, CancellationToken ct)
    {
        var c = await db.Candidates.AsNoTracking().Include(x => x.Technology).FirstOrDefaultAsync(x => x.Id == request.Id, ct)
            ?? throw new NotFoundException("Candidate");
        return new CandidateDetailDto(c.Id, c.RegistrationNumber, c.FullName, c.FatherName, c.TechnologyId, c.Technology.Name, c.IsActive,
            await reader.ReadAsync(r => r.CandidateId == c.Id, ct), c.RowVersion);
    }

    public async Task<int> Handle(SaveCandidateCommand c, CancellationToken ct)
    {
        var number = c.RegistrationNumber.Trim().ToUpperInvariant();
        if (await db.Candidates.AnyAsync(x => x.RegistrationNumber == number && x.Id != c.Id, ct))
            throw new ConflictException("A candidate with this registration number already exists.");
        if (!await db.Technologies.AnyAsync(t => t.Id == c.TechnologyId, ct)) throw new BusinessRuleException("The selected technology does not exist.");

        if (c.Id is null)
        {
            var created = new Candidate
            {
                RegistrationNumber = number, FullName = c.FullName.Trim(), FatherName = c.FatherName.NullIfBlank(),
                TechnologyId = c.TechnologyId, IsActive = c.IsActive
            };
            db.Candidates.Add(created);
            await db.SaveNewAsync(audit, created, AuditActions.CandidateCreated, $"Added candidate {number}.", null, ct);
            return created.Id;
        }
        var candidate = await db.Candidates.FirstOrDefaultAsync(x => x.Id == c.Id, ct) ?? throw new NotFoundException("Candidate");
        candidate.EnsureUnchanged(c.RowVersion);
        // The roll number was checked against these two, so they are fixed once a registration relies on them.
        if ((candidate.RegistrationNumber != number || candidate.TechnologyId != c.TechnologyId)
            && await db.ExamRegistrations.AnyAsync(r => r.CandidateId == candidate.Id, ct))
            throw new BusinessRuleException("The registration number and technology cannot change after the candidate has been registered for an examination.");
        var before = new { candidate.RegistrationNumber, candidate.FullName, candidate.FatherName, candidate.TechnologyId, candidate.IsActive };
        (candidate.RegistrationNumber, candidate.FullName, candidate.FatherName, candidate.TechnologyId, candidate.IsActive) =
            (number, c.FullName.Trim(), c.FatherName.NullIfBlank(), c.TechnologyId, c.IsActive);
        audit.AddFor(candidate, AuditActions.CandidateUpdated, $"Updated candidate {number}.", new
        {
            before,
            after = new { candidate.RegistrationNumber, candidate.FullName, candidate.FatherName, candidate.TechnologyId, candidate.IsActive }
        });
        await db.SaveChangesAsync(ct);
        return candidate.Id;
    }
}
