using GradeX.Domain.Common;

namespace GradeX.Domain.Academics;

public class Candidate : AuditableEntity
{
    /// <summary>Permanent PBTE registration number. The roll number belongs to a registration and changes per examination.</summary>
    public required string RegistrationNumber { get; set; }
    public required string FullName { get; set; }
    public string? FatherName { get; set; }
    public int TechnologyId { get; set; }
    public Technology Technology { get; set; } = null!;
    public ICollection<ExamRegistration> Registrations { get; set; } = [];
}

/// <summary>A row of the official roll number list issued for an examination. Registrations are checked against it.</summary>
public class OfficialRollNumber : AuditableEntity
{
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    public required string RollNumber { get; set; }
    public required string RegistrationNumber { get; set; }
    public required string CandidateName { get; set; }
    public string? FatherName { get; set; }
    public int TechnologyId { get; set; }
    public Technology Technology { get; set; } = null!;
    public string? Centre { get; set; }
    /// <summary>The subjects the candidate is entered for. Empty means every subject of the technology.</summary>
    public List<string> SubjectCodes { get; set; } = [];

    public bool IsEnteredFor(string subjectCode) => SubjectCodes.Count == 0 || SubjectCodes.Contains(subjectCode, StringComparer.OrdinalIgnoreCase);

    /// <summary>Why this row does not describe the candidate, or null when it does.</summary>
    public string? FindMismatch(Candidate candidate)
    {
        if (!Same(RegistrationNumber, candidate.RegistrationNumber))
            return $"Roll number {RollNumber} officially belongs to registration number {RegistrationNumber}, not {candidate.RegistrationNumber}.";
        if (!Same(CandidateName, candidate.FullName))
            return $"The official list names {CandidateName} for {RollNumber}, but the candidate record says {candidate.FullName}.";
        if (TechnologyId != candidate.TechnologyId)
            return $"The official list has a different technology for {RollNumber} than the candidate record.";
        return null;
    }

    private static bool Same(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
    private static string Normalize(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

public enum RegistrationStatus { Registered, Cancelled }

/// <summary>One candidate in one examination.</summary>
public class ExamRegistration : AuditableEntity
{
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    public int CandidateId { get; set; }
    public Candidate Candidate { get; set; } = null!;
    public int TechnologyId { get; set; }
    public Technology Technology { get; set; } = null!;
    public required string RollNumber { get; set; }
    public RegistrationStatus Status { get; set; }
    public ICollection<RegistrationSubject> Subjects { get; set; } = [];
}

public class RegistrationSubject
{
    public int Id { get; set; }
    public int RegistrationId { get; set; }
    public ExamRegistration Registration { get; set; } = null!;
    public int ExaminationSubjectId { get; set; }
    public ExaminationSubject ExaminationSubject { get; set; } = null!;
}
