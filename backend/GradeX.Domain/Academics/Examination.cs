using GradeX.Domain.Common;

namespace GradeX.Domain.Academics;

public enum ExaminationStatus { Draft, Scheduled, InProgress, Completed, Cancelled }

public class Examination : AuditableEntity
{
    /// <summary>The unique identifier printed on official documents.</summary>
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int AcademicSessionId { get; set; }
    public AcademicSession AcademicSession { get; set; } = null!;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public ExaminationStatus Status { get; set; }
    public bool IsRegistrationOpen { get; set; }
    public ICollection<ExaminationSubject> Subjects { get; set; } = [];

    /// <summary>Dates, subjects and papers may still change.</summary>
    public bool IsPlanning => Status is ExaminationStatus.Draft or ExaminationStatus.Scheduled;
    public bool IsFinished => Status is ExaminationStatus.Completed or ExaminationStatus.Cancelled;

    public bool CanMoveTo(ExaminationStatus next) => (Status, next) switch
    {
        (ExaminationStatus.Draft, ExaminationStatus.Scheduled) => true,
        (ExaminationStatus.Scheduled, ExaminationStatus.Draft or ExaminationStatus.InProgress) => true,
        (ExaminationStatus.InProgress, ExaminationStatus.Completed) => true,
        (ExaminationStatus.Draft or ExaminationStatus.Scheduled or ExaminationStatus.InProgress, ExaminationStatus.Cancelled) => true,
        _ => false
    };
}

/// <summary>
/// A subject examined for one technology. Marks are copied from the subject, so changing the subject later
/// does not alter an examination that already uses it.
/// </summary>
public class ExaminationSubject
{
    public int Id { get; set; }
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    public int TechnologyId { get; set; }
    public Technology Technology { get; set; } = null!;
    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
    public decimal MaximumMarks { get; set; }
    public decimal PassingMarks { get; set; }
}
