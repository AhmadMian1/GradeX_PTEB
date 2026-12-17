using GradeX.Application.Common;
using GradeX.Application.Features.Papers;
using GradeX.Domain.Academics;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Marking;

/// <summary>A question that receives an answer, with where it stands in the paper.</summary>
public sealed record MarkableQuestionDto(int Id, string Part, string Number, string Text, AnswerType AnswerType, decimal MaximumMarks)
{
    public static MarkableQuestionDto From(Question q) => new(q.Id, q.Part.Title, PaperRules.FullNumber(q), q.Text, q.AnswerType, q.MaximumMarks);
}

/// <summary>Checks shared by answer keys and rubrics.</summary>
public sealed class MarkingSupport(IApplicationDbContext db)
{
    public async Task<PaperVersion> LoadPaperVersionAsync(int id, CancellationToken ct) =>
        await db.PaperVersions.AsNoTrackingWithIdentityResolution().WithStructureAsync(id, ct) ?? throw new NotFoundException("Paper version");

    /// <summary>Keys and rubrics describe fixed questions, so they can be written only once the paper version is approved.</summary>
    public async Task<PaperVersion> LoadWritablePaperVersionAsync(int id, CancellationToken ct)
    {
        var version = await LoadPaperVersionAsync(id, ct);
        version.Paper.Examination.EnsureNotFinished();
        return version.Status switch
        {
            DocumentStatus.Approved => version,
            DocumentStatus.Draft => throw new BusinessRuleException("Approve the paper version first, so that its questions cannot change."),
            _ => throw new BusinessRuleException("This paper version has been replaced. Work on the current version instead.")
        };
    }

    public static Question FindLeaf(PaperVersion version, int questionId) =>
        PaperRules.Leaves(version).FirstOrDefault(q => q.Id == questionId) ?? throw new NotFoundException("Question");

    public static void EnsureDraft(VersionedDocument document)
    {
        if (document.Status != DocumentStatus.Draft)
            throw new BusinessRuleException("This version is approved and locked. Start a new version to make changes.");
    }
}
