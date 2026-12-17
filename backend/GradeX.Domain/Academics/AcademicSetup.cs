using GradeX.Domain.Common;

namespace GradeX.Domain.Academics;

/// <summary>An academic session such as "2025-2026".</summary>
public class AcademicSession : AuditableEntity
{
    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

/// <summary>A technology or trade, for example Civil Technology.</summary>
public class Technology : AuditableEntity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public ICollection<TechnologySubject> Subjects { get; set; } = [];
}

public class Subject : AuditableEntity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public decimal MaximumMarks { get; set; }
    public decimal PassingMarks { get; set; }
    public ICollection<TechnologySubject> Technologies { get; set; } = [];
}

/// <summary>The curriculum: which subjects a technology teaches.</summary>
public class TechnologySubject
{
    public int TechnologyId { get; set; }
    public Technology Technology { get; set; } = null!;
    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
}
