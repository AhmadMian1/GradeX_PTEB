using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Academics;

public sealed record AcademicSessionDto(int Id, string Name, DateOnly StartDate, DateOnly EndDate, bool IsActive, int ExaminationCount, byte[] RowVersion);
public sealed record TechnologyDto(int Id, string Code, string Name, bool IsActive, int SubjectCount, byte[] RowVersion);
public sealed record SubjectDto(int Id, string Code, string Name, decimal MaximumMarks, decimal PassingMarks, bool IsActive,
    IReadOnlyList<OptionDto> Technologies, byte[] RowVersion);

public sealed record GetSessionsQuery(string? Search = null, bool? IsActive = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<AcademicSessionDto>>, IPagedQuery;
public sealed record GetTechnologiesQuery(string? Search = null, bool? IsActive = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<TechnologyDto>>, IPagedQuery;
public sealed record GetSubjectsQuery(string? Search = null, int? TechnologyId = null, bool? IsActive = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<SubjectDto>>, IPagedQuery;

public sealed record SubjectOptionDto(int Id, string Code, string Name, IReadOnlyList<int> TechnologyIds);
/// <summary>Active records for pickers.</summary>
public sealed record AcademicOptionsDto(IReadOnlyList<OptionDto> Sessions, IReadOnlyList<OptionDto> Technologies, IReadOnlyList<SubjectOptionDto> Subjects);
public sealed record GetAcademicOptionsQuery : IRequest<AcademicOptionsDto>;

/// <summary>For the save commands a null id creates a record; otherwise RowVersion is required.</summary>
public sealed record SaveSessionCommand(int? Id, string Name, DateOnly StartDate, DateOnly EndDate, bool IsActive = true, byte[]? RowVersion = null) : IRequest<int>;
public sealed record SaveTechnologyCommand(int? Id, string Code, string Name, bool IsActive = true, byte[]? RowVersion = null) : IRequest<int>;
public sealed record SaveSubjectCommand(int? Id, string Code, string Name, decimal MaximumMarks, decimal PassingMarks,
    IReadOnlyList<int> TechnologyIds, bool IsActive = true, byte[]? RowVersion = null) : IRequest<int>;

internal sealed class GetSessionsValidator : AbstractValidator<GetSessionsQuery>
{
    public GetSessionsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); }
}
internal sealed class GetTechnologiesValidator : AbstractValidator<GetTechnologiesQuery>
{
    public GetTechnologiesValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); }
}
internal sealed class GetSubjectsValidator : AbstractValidator<GetSubjectsQuery>
{
    public GetSubjectsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); }
}
internal sealed class SaveSessionValidator : AbstractValidator<SaveSessionCommand>
{
    public SaveSessionValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(50);
        RuleFor(c => c.StartDate).NotEmpty();
        RuleFor(c => c.EndDate).GreaterThan(c => c.StartDate).WithMessage("The end date must be after the start date.");
    }
}
internal sealed class SaveTechnologyValidator : AbstractValidator<SaveTechnologyCommand>
{
    public SaveTechnologyValidator() { RuleFor(c => c.Code).Code(); RuleFor(c => c.Name).NotEmpty().MaximumLength(150); }
}
internal sealed class SaveSubjectValidator : AbstractValidator<SaveSubjectCommand>
{
    public SaveSubjectValidator()
    {
        RuleFor(c => c.Code).Code();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(150);
        RuleFor(c => c.MaximumMarks).Marks();
        RuleFor(c => c.PassingMarks).Marks();
        RuleFor(c => c.PassingMarks).LessThanOrEqualTo(c => c.MaximumMarks).WithMessage("Passing marks cannot exceed the maximum marks.");
        RuleFor(c => c.TechnologyIds).NotEmpty().WithMessage("Choose at least one technology.");
    }
}

internal sealed class AcademicSetupQueries(IApplicationDbContext db) :
    IRequestHandler<GetSessionsQuery, PagedResult<AcademicSessionDto>>,
    IRequestHandler<GetTechnologiesQuery, PagedResult<TechnologyDto>>,
    IRequestHandler<GetSubjectsQuery, PagedResult<SubjectDto>>,
    IRequestHandler<GetAcademicOptionsQuery, AcademicOptionsDto>
{
    public Task<PagedResult<AcademicSessionDto>> Handle(GetSessionsQuery q, CancellationToken ct)
    {
        var sessions = db.AcademicSessions.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search) sessions = sessions.Where(s => s.Name.Contains(search));
        if (q.IsActive is { } active) sessions = sessions.Where(s => s.IsActive == active);
        return sessions.OrderByDescending(s => s.StartDate).ThenBy(s => s.Id).Select(s => new AcademicSessionDto(
            s.Id, s.Name, s.StartDate, s.EndDate, s.IsActive, db.Examinations.Count(e => e.AcademicSessionId == s.Id), s.RowVersion))
            .ToPagedResultAsync(q, ct);
    }

    public Task<PagedResult<TechnologyDto>> Handle(GetTechnologiesQuery q, CancellationToken ct)
    {
        var technologies = db.Technologies.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            technologies = technologies.Where(t => t.Name.Contains(search) || t.Code.Contains(search));
        if (q.IsActive is { } active) technologies = technologies.Where(t => t.IsActive == active);
        return technologies.OrderBy(t => t.Code).Select(t => new TechnologyDto(t.Id, t.Code, t.Name, t.IsActive, t.Subjects.Count, t.RowVersion))
            .ToPagedResultAsync(q, ct);
    }

    public Task<PagedResult<SubjectDto>> Handle(GetSubjectsQuery q, CancellationToken ct)
    {
        var subjects = db.Subjects.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            subjects = subjects.Where(s => s.Name.Contains(search) || s.Code.Contains(search));
        if (q.TechnologyId is { } technologyId) subjects = subjects.Where(s => s.Technologies.Any(t => t.TechnologyId == technologyId));
        if (q.IsActive is { } active) subjects = subjects.Where(s => s.IsActive == active);
        return subjects.OrderBy(s => s.Code).Select(s => new SubjectDto(s.Id, s.Code, s.Name, s.MaximumMarks, s.PassingMarks, s.IsActive,
            s.Technologies.OrderBy(t => t.Technology.Code).Select(t => new OptionDto(t.TechnologyId, t.Technology.Name)).ToList(), s.RowVersion))
            .ToPagedResultAsync(q, ct);
    }

    public async Task<AcademicOptionsDto> Handle(GetAcademicOptionsQuery request, CancellationToken ct) => new(
        await db.AcademicSessions.AsNoTracking().Where(s => s.IsActive).OrderByDescending(s => s.StartDate)
            .Select(s => new OptionDto(s.Id, s.Name)).ToListAsync(ct),
        await db.Technologies.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Name)
            .Select(t => new OptionDto(t.Id, t.Name)).ToListAsync(ct),
        await db.Subjects.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name)
            .Select(s => new SubjectOptionDto(s.Id, s.Code, s.Name, s.Technologies.Select(t => t.TechnologyId).ToList())).ToListAsync(ct));
}

internal sealed class AcademicSetupCommands(IApplicationDbContext db, AuditService audit) :
    IRequestHandler<SaveSessionCommand, int>, IRequestHandler<SaveTechnologyCommand, int>, IRequestHandler<SaveSubjectCommand, int>
{
    public async Task<int> Handle(SaveSessionCommand c, CancellationToken ct)
    {
        var name = c.Name.Trim();
        if (await db.AcademicSessions.AnyAsync(s => s.Name == name && s.Id != c.Id, ct))
            throw new ConflictException("A session with this name already exists.");

        if (c.Id is null)
        {
            var created = new AcademicSession { Name = name, StartDate = c.StartDate, EndDate = c.EndDate, IsActive = c.IsActive };
            db.AcademicSessions.Add(created);
            await db.SaveNewAsync(audit, created, AuditActions.AcademicSessionCreated, $"Created session {name}.", null, ct);
            return created.Id;
        }
        var session = await db.AcademicSessions.FirstOrDefaultAsync(s => s.Id == c.Id, ct) ?? throw new NotFoundException("Session");
        session.EnsureUnchanged(c.RowVersion);
        var before = new { session.Name, session.StartDate, session.EndDate, session.IsActive };
        (session.Name, session.StartDate, session.EndDate, session.IsActive) = (name, c.StartDate, c.EndDate, c.IsActive);
        audit.AddFor(session, AuditActions.AcademicSessionUpdated, $"Updated session {name}.",
            new { before, after = new { session.Name, session.StartDate, session.EndDate, session.IsActive } });
        await db.SaveChangesAsync(ct);
        return session.Id;
    }

    public async Task<int> Handle(SaveTechnologyCommand c, CancellationToken ct)
    {
        string code = c.Code.Trim().ToUpperInvariant(), name = c.Name.Trim();
        if (await db.Technologies.AnyAsync(t => (t.Code == code || t.Name == name) && t.Id != c.Id, ct))
            throw new ConflictException("A technology with this code or name already exists.");

        if (c.Id is null)
        {
            var created = new Technology { Code = code, Name = name, IsActive = c.IsActive };
            db.Technologies.Add(created);
            await db.SaveNewAsync(audit, created, AuditActions.TechnologyCreated, $"Created technology {name}.", null, ct);
            return created.Id;
        }
        var technology = await db.Technologies.FirstOrDefaultAsync(t => t.Id == c.Id, ct) ?? throw new NotFoundException("Technology");
        technology.EnsureUnchanged(c.RowVersion);
        var before = new { technology.Code, technology.Name, technology.IsActive };
        (technology.Code, technology.Name, technology.IsActive) = (code, name, c.IsActive);
        audit.AddFor(technology, AuditActions.TechnologyUpdated, $"Updated technology {name}.",
            new { before, after = new { technology.Code, technology.Name, technology.IsActive } });
        await db.SaveChangesAsync(ct);
        return technology.Id;
    }

    public async Task<int> Handle(SaveSubjectCommand c, CancellationToken ct)
    {
        string code = c.Code.Trim().ToUpperInvariant(), name = c.Name.Trim();
        if (await db.Subjects.AnyAsync(s => s.Code == code && s.Id != c.Id, ct))
            throw new ConflictException("A subject with this code already exists.");
        var technologyIds = c.TechnologyIds.Distinct().Order().ToList();
        if (await db.Technologies.CountAsync(t => technologyIds.Contains(t.Id), ct) != technologyIds.Count)
            throw new BusinessRuleException("One or more selected technologies do not exist.");

        if (c.Id is null)
        {
            var created = new Subject
            {
                Code = code, Name = name, MaximumMarks = c.MaximumMarks, PassingMarks = c.PassingMarks, IsActive = c.IsActive,
                Technologies = [.. technologyIds.Select(id => new TechnologySubject { TechnologyId = id })]
            };
            db.Subjects.Add(created);
            await db.SaveNewAsync(audit, created, AuditActions.SubjectCreated, $"Created subject {code} {name}.",
                new { c.MaximumMarks, c.PassingMarks, technologyIds }, ct);
            return created.Id;
        }
        var subject = await db.Subjects.Include(s => s.Technologies).FirstOrDefaultAsync(s => s.Id == c.Id, ct) ?? throw new NotFoundException("Subject");
        subject.EnsureUnchanged(c.RowVersion);
        object Snapshot() => new
        {
            subject.Code, subject.Name, subject.MaximumMarks, subject.PassingMarks, subject.IsActive,
            TechnologyIds = subject.Technologies.Select(t => t.TechnologyId).Order().ToList()
        };
        var before = Snapshot();
        (subject.Code, subject.Name, subject.MaximumMarks, subject.PassingMarks, subject.IsActive) =
            (code, name, c.MaximumMarks, c.PassingMarks, c.IsActive);
        foreach (var removed in subject.Technologies.Where(t => !technologyIds.Contains(t.TechnologyId)).ToList()) subject.Technologies.Remove(removed);
        foreach (var id in technologyIds.Where(id => subject.Technologies.All(t => t.TechnologyId != id)))
            subject.Technologies.Add(new TechnologySubject { TechnologyId = id });
        audit.AddFor(subject, AuditActions.SubjectUpdated, $"Updated subject {code} {name}.", new { before, after = Snapshot() });
        await db.SaveChangesAsync(ct);
        return subject.Id;
    }
}
