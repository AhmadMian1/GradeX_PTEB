using GradeX.Application.Common;
using GradeX.Application.Features.Papers;
using GradeX.Domain.Academics;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Marking;

/// <summary>Everything marking needs for one paper, approved throughout: questions, answer key and rubric.</summary>
public sealed record EvaluationPackageDto(int PaperId, string Title, string SubjectCode, string PaperType, PaperVersionDto Paper, AnswerKeyDto AnswerKey, RubricDto Rubric);

/// <summary>
/// The only way scanning and AI evaluation obtain marking data. It fails unless the paper, key and rubric are all
/// approved, so an unapproved rubric can never reach operational evaluation.
/// </summary>
public sealed record GetEvaluationPackageQuery(int PaperId) : IRequest<EvaluationPackageDto>;

internal sealed class GetEvaluationPackageHandler(IApplicationDbContext db, MarkingSupport support) : IRequestHandler<GetEvaluationPackageQuery, EvaluationPackageDto>
{
    public async Task<EvaluationPackageDto> Handle(GetEvaluationPackageQuery request, CancellationToken ct)
    {
        var paper = await db.Papers.AsNoTracking().Include(p => p.Subject).FirstOrDefaultAsync(p => p.Id == request.PaperId, ct) ?? throw new NotFoundException("Paper");
        var versionId = await db.PaperVersions.Where(v => v.PaperId == paper.Id && v.Status == DocumentStatus.Approved).Select(v => (int?)v.Id).FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("This paper has no approved version yet.");
        var key = await db.AnswerKeys.AsNoTracking().Include(k => k.Items).FirstOrDefaultAsync(k => k.PaperVersionId == versionId && k.Status == DocumentStatus.Approved, ct)
            ?? throw new BusinessRuleException("This paper has no approved answer key yet.");
        var rubric = await db.MarkingRubrics.AsNoTracking().Include(r => r.Items).ThenInclude(i => i.Points)
            .FirstOrDefaultAsync(r => r.PaperVersionId == versionId && r.Status == DocumentStatus.Approved, ct)
            ?? throw new BusinessRuleException("This paper has no approved marking rubric yet, so it cannot be evaluated.");
        var version = await support.LoadPaperVersionAsync(versionId, ct);
        return new EvaluationPackageDto(paper.Id, paper.Title, paper.Subject.Code, paper.PaperType, version.ToDto(),
            AnswerKeyHandlers.ToDto(key, version), RubricHandlers.ToDto(rubric, version));
    }
}
