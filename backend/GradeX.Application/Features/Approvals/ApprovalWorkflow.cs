using GradeX.Application.Features.Users;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Approvals;

public enum DocumentKind { Paper, AnswerKey, Rubric }

/// <summary>
/// Maker-checker rule for papers, answer keys and rubrics: whoever created, edited or submitted a version cannot approve
/// or reject it. There is no exception, not even for a Super Admin.
/// </summary>
public sealed class ApprovalWorkflow(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock)
{
    /// <summary>Adds to the approval history of a document. Saved together with the change it describes.</summary>
    public void Record(VersionedDocument document, DocumentEventType type, string description, string? comment = null, int? userId = null) =>
        document.Events.Add(new DocumentEvent
        {
            Type = type, UserId = userId ?? currentUser.RequireUserId(), OccurredAt = clock.GetUtcNow().UtcDateTime,
            Description = description.Length > 500 ? description[..500] : description, Comment = comment
        });

    public IQueryable<DocumentEvent> EventsOf(DocumentKind kind, int id) => kind switch
    {
        DocumentKind.Paper => db.DocumentEvents.Where(e => e.PaperVersionId == id),
        DocumentKind.AnswerKey => db.DocumentEvents.Where(e => e.AnswerKeyId == id),
        _ => db.DocumentEvents.Where(e => e.MarkingRubricId == id)
    };

    public Task<bool> IsOwnWorkAsync(DocumentKind kind, int id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return EventsOf(kind, id).AnyAsync(e => e.UserId == userId && DocumentEvent.MakerTypes.Contains(e.Type), ct);
    }

    public async Task EnsureCanReviewAsync(VersionedDocument document, DocumentKind kind, CancellationToken ct)
    {
        if (document.Status == DocumentStatus.Draft) throw new BusinessRuleException("Submit this version for approval first.");
        if (document.Status != DocumentStatus.Submitted) throw new BusinessRuleException("This version has already been approved.");
        if (await IsOwnWorkAsync(kind, document.Id, ct))
            throw new BusinessRuleException("You created, edited or submitted this version, so another person must review it.");
    }

    public void Approve(VersionedDocument document, string? comment = null)
    {
        (document.Status, document.ApprovedAt, document.ApprovedBy) = (DocumentStatus.Approved, clock.GetUtcNow().UtcDateTime, currentUser.RequireUserId());
        Record(document, DocumentEventType.Approved, "Approved", comment.NullIfBlank());
    }

    public static void EnsureDraft(VersionedDocument document)
    {
        if (document.Status == DocumentStatus.Draft) return;
        throw new BusinessRuleException(document.Status == DocumentStatus.Submitted
            ? "This version is waiting for approval and locked. Withdraw it to make changes."
            : "This version is approved and locked. Start a new version to make changes.");
    }

    /// <summary>Names the fields that differ, for example " (marks, answer type)". Values stay out, because papers and answers are confidential.</summary>
    public static string ChangedFields(params (string Name, object? Before, object? After)[] fields)
    {
        static bool Same(object? a, object? b) => a is List<string> x && b is List<string> y ? x.SequenceEqual(y) : Equals(a, b);
        var changed = fields.Where(f => !Same(f.Before, f.After)).Select(f => f.Name).ToList();
        return changed.Count == 0 ? "" : $" ({string.Join(", ", changed)})";
    }
}
