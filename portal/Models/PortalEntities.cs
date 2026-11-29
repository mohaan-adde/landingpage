using System.ComponentModel.DataAnnotations;

namespace portal.Models;

public class SchoolClass
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}

public class Student
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    [Required, MaxLength(40)]
    public string StudentNumber { get; set; } = string.Empty;

    public int ClassId { get; set; }
    public SchoolClass Class { get; set; } = null!;

    [MaxLength(150)]
    public string FacultyName { get; set; } = "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY";

    [MaxLength(100)]
    public string DepartmentName { get; set; } = "IT";

    [MaxLength(20)]
    public string IntakeYear { get; set; } = "2024";

    [MaxLength(50)]
    public string AcademicLevel { get; set; } = "Undergraduate";

    public ICollection<Mark> Marks { get; set; } = new List<Mark>();
}

public class Subject
{
    public int Id { get; set; }

    [Required, MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public int CreditHours { get; set; } = 3;

    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}

public class AcademicTerm
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }

    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}

public class Assessment
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public int SchoolClassId { get; set; }
    public SchoolClass SchoolClass { get; set; } = null!;

    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    public int AcademicTermId { get; set; }
    public AcademicTerm AcademicTerm { get; set; } = null!;

    [Range(0.01, 99999.99)]
    public decimal MaxScore { get; set; }

    public DateOnly AssessmentDate { get; set; }

    public bool IsPublished { get; set; } = true;

    [MaxLength(30)]
    public string Status { get; set; } = "Published"; // "Draft", "Reviewed", "Published"

    public ICollection<Mark> Marks { get; set; } = new List<Mark>();
}

public class Mark
{
    public int Id { get; set; }

    public int AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;

    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;

    [Range(0, 99999.99)]
    public decimal Score { get; set; }

    [Required]
    public string EnteredByUserId { get; set; } = string.Empty;
    public ApplicationUser EnteredBy { get; set; } = null!;

    public DateTime EnteredAtUtc { get; set; }

    public bool IsPublished { get; set; } = true;
}
