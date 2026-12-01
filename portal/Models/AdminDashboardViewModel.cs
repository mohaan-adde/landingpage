using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using portal.Services;

namespace portal.Models;

public class AdminDashboardViewModel
{
    public string? Message { get; set; }
    public string? MessageType { get; set; } = "info"; // "success", "danger", "warning", "info"

    public int TotalStudents => StudentRows.Count;
    public int TotalSubjects => Subjects.Count;
    public int TotalAssessments => AssessmentRows.Count;
    public int TotalMarks => MarkRows.Count;

    public int PublishedMarks => MarkRows.Count(m => m.IsPublished);
    public int PendingMarks => MarkRows.Count(m => !m.IsPublished);

    public IReadOnlyList<SelectListItem> Subjects { get; set; } = [];
    public IReadOnlyList<SubjectItemViewModel> SubjectList { get; set; } = [];
    public IReadOnlyList<SelectListItem> Terms { get; set; } = [];
    public IReadOnlyList<SelectListItem> Assessments { get; set; } = [];
    public IReadOnlyList<SelectListItem> Students { get; set; } = [];
    public IReadOnlyList<AdminStudentRow> StudentRows { get; set; } = [];
    public IReadOnlyList<AdminAssessmentRow> AssessmentRows { get; set; } = [];
    public IReadOnlyList<AdminMarkRow> MarkRows { get; set; } = [];
    public IReadOnlyList<AuditLog> RecentAuditLogs { get; set; } = [];

    // Used to auto-open the marks modal from the completeness report.
    public int? FocusStudentId { get; set; }
    public int? FocusTermId { get; set; }
}

public class SubjectItemViewModel
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int CreditHours { get; set; } = 3;
}

public class AdminStudentRow
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string StudentNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int SemesterId { get; set; }
    public string SemesterName { get; set; } = string.Empty;
    public string FacultyName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string IntakeYear { get; set; } = string.Empty;
    public string AcademicLevel { get; set; } = string.Empty;
    public int TotalMarks { get; set; }
}

public class AdminAssessmentRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string TermName { get; set; } = string.Empty;
    public decimal MaxScore { get; set; }
    public DateOnly AssessmentDate { get; set; }
    public bool IsPublished { get; set; } = true;
    public string Status { get; set; } = "Published";
}

public class AdminMarkRow
{
    public int Id { get; set; }
    public string StudentNumber { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string AssessmentName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string TermName { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public decimal MaxScore { get; set; }
    public bool IsPublished { get; set; } = true;
    public decimal Percentage => MaxScore > 0 ? Math.Round((Score / MaxScore) * 100, 1) : 0;
    public string Grade => StudentMarksViewModel.CalculateGrade(Score);
}

public class SaveSemesterMarksViewModel
{
    [Required]
    public int StudentId { get; set; }

    [Required]
    public int AcademicTermId { get; set; }

    public bool IsPublished { get; set; } = true;

    public List<SubjectMarkInput> Marks { get; set; } = [];
}

public class SubjectMarkInput
{
    public int SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public decimal? Score { get; set; }
}

public class AddSubjectViewModel
{
    [Required, StringLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(1, 12)]
    public int CreditHours { get; set; } = 3;
}

public class AddTermViewModel
{
    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
}

public class AddAssessmentViewModel
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    public int SubjectId { get; set; }
    public int AcademicTermId { get; set; }
    [Range(0.01, 99999.99)]
    public decimal MaxScore { get; set; } = 100;
    public DateOnly AssessmentDate { get; set; }
    public bool IsPublished { get; set; } = true;
    public string Status { get; set; } = "Published";
}

public class AddStudentViewModel
{
    [Required, StringLength(256)]
    public string UserName { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string StudentNumber { get; set; } = string.Empty;

    [Required, MinLength(8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Please select the semester the student is enrolled in.")]
    public int SemesterId { get; set; }

    [StringLength(150)]
    public string FacultyName { get; set; } = "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY";

    [StringLength(100)]
    public string DepartmentName { get; set; } = "IT";

    [StringLength(20)]
    public string IntakeYear { get; set; } = "2024";

    [StringLength(50)]
    public string AcademicLevel { get; set; } = "Undergraduate";
}

public class EditStudentViewModel
{
    public int StudentId { get; set; }

    [Required, StringLength(256)]
    public string UserName { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string StudentNumber { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Please select a semester.")]
    public int SemesterId { get; set; }

    [StringLength(150)]
    public string FacultyName { get; set; } = "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY";

    [StringLength(100)]
    public string DepartmentName { get; set; } = "IT";

    [StringLength(20)]
    public string IntakeYear { get; set; } = "2024";

    [StringLength(50)]
    public string AcademicLevel { get; set; } = "Undergraduate";
}

public class ResetStudentPasswordViewModel
{
    public int StudentId { get; set; }
    [Required, MinLength(8)]
    public string NewPassword { get; set; } = string.Empty;
}

public class AddMarkViewModel
{
    public int StudentId { get; set; }
    public int AssessmentId { get; set; }
    [Range(0, 99999.99)]
    public decimal Score { get; set; }
    public bool IsPublished { get; set; } = true;
}

public class UpdateMarkViewModel
{
    public int MarkId { get; set; }
    [Range(0, 99999.99)]
    public decimal Score { get; set; }
    public bool IsPublished { get; set; } = true;
}

public class MissingMarksViewModel
{
    public int? SelectedTermId { get; set; }
    public string SelectedTermName { get; set; } = string.Empty;
    public IReadOnlyList<SelectListItem> Terms { get; set; } = [];
    public int TotalSubjects { get; set; }
    public IReadOnlyList<MissingMarksRow> Rows { get; set; } = [];
}

public class MissingMarksRow
{
    public int StudentId { get; set; }
    public string StudentNumber { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public int CompletedUnits { get; set; }
    public int TotalUnits { get; set; }
    public bool IsComplete => TotalUnits > 0 && CompletedUnits >= TotalUnits;
    public IReadOnlyList<string> MissingUnits { get; set; } = [];
}
