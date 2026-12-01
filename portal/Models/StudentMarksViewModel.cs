using Microsoft.AspNetCore.Mvc.Rendering;

namespace portal.Models;

public class StudentMarksViewModel
{
    public string StudentName { get; set; } = string.Empty;
    public string StudentNumber { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string FacultyName { get; set; } = "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY";
    public string DepartmentName { get; set; } = "IT";
    public string IntakeYear { get; set; } = "2024";
    public string AcademicLevel { get; set; } = "Undergraduate";

    public int? SelectedTermId { get; set; }
    public string SelectedTermName { get; set; } = string.Empty;
    public IReadOnlyList<SelectListItem> AvailableTerms { get; set; } = [];
    public IReadOnlyList<StudentMarkViewModel> Marks { get; set; } = [];

    public int DoneUnits => Marks.Count;
    public int TotalCreditHours => Marks.Sum(m => m.CreditHours);
    public decimal TotalAverageMarks => Marks.Count > 0 ? Math.Round(Marks.Average(m => m.Score), 3) : 0;
    public decimal SemesterGpa => CalculateGpa(Marks);
    public string OverallGrade => CalculateGrade(TotalAverageMarks);

    public static string CalculateGrade(decimal score) => score switch
    {
        >= 90 => "A+",
        >= 85 => "A",
        >= 80 => "B+",
        >= 75 => "B",
        >= 70 => "C+",
        >= 65 => "C",
        >= 60 => "D+",
        >= 50 => "D",
        _ => "F"
    };

    public static decimal GradeToPoint(string grade) => grade switch
    {
        "A+" or "A" => 4.0m,
        "B+" => 3.5m,
        "B" => 3.0m,
        "C+" => 2.5m,
        "C" => 2.0m,
        "D+" => 1.5m,
        "D" => 1.0m,
        _ => 0.0m
    };

    public static decimal CalculateGpa(IEnumerable<StudentMarkViewModel> marks)
    {
        var markList = marks.ToList();
        if (markList.Count == 0) return 0.00m;
        var totalPoints = markList.Sum(m => GradeToPoint(m.Grade) * (m.CreditHours > 0 ? m.CreditHours : 3));
        var totalCredits = markList.Sum(m => m.CreditHours > 0 ? m.CreditHours : 3);
        return totalCredits > 0 ? Math.Round(totalPoints / totalCredits, 2) : 0.00m;
    }
}

public class StudentMarkViewModel
{
    public int UnitNumber { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Assessment { get; set; } = string.Empty;
    public string Term { get; set; } = string.Empty;
    public int CreditHours { get; set; } = 3;
    public decimal Score { get; set; }
    public decimal MaxScore { get; set; } = 100;
    public DateOnly AssessmentDate { get; set; }
    public string Status => Score >= 50 ? "Pass" : "Fail";
    public decimal Percentage => MaxScore > 0 ? Math.Round((Score / MaxScore) * 100, 1) : 0;
    public string Grade => StudentMarksViewModel.CalculateGrade(Score);
}

public class StudentDashboardViewModel
{
    public string StudentName { get; set; } = string.Empty;
    public string StudentNumber { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string FacultyName { get; set; } = "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY";
    public string DepartmentName { get; set; } = "IT";
    public string IntakeYear { get; set; } = "2024";
    public string AcademicLevel { get; set; } = "Undergraduate";
    public string CurrentSemester { get; set; } = string.Empty;

    public int CompletedCourses { get; set; }
    public int TotalCreditHours { get; set; }
    public decimal OverallAverageMarks { get; set; }
    public decimal OverallCgpa { get; set; }
    public string OverallGrade { get; set; } = string.Empty;

    public string LatestSemesterName { get; set; } = string.Empty;
    public decimal LatestSemesterGpa { get; set; }
    public decimal LatestSemesterAverage { get; set; }
    public string LatestSemesterGrade { get; set; } = string.Empty;
    public string LatestPublicationStatus { get; set; } = "Published";

    public IReadOnlyList<StudentMarkViewModel> RecentMarks { get; set; } = [];
    public IReadOnlyList<SemesterHistoryItem> SemesterSummaries { get; set; } = [];
}

public class AcademicHistoryViewModel
{
    public string StudentName { get; set; } = string.Empty;
    public string StudentNumber { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string FacultyName { get; set; } = "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY";
    public string DepartmentName { get; set; } = "IT";
    public string IntakeYear { get; set; } = "2024";
    public string AcademicLevel { get; set; } = "Undergraduate";
    public decimal OverallCgpa { get; set; }
    public decimal OverallAverage { get; set; }
    public int TotalCompletedCredits { get; set; }
    public IReadOnlyList<SemesterHistoryItem> Semesters { get; set; } = [];
}

public class SemesterHistoryItem
{
    public int TermId { get; set; }
    public string TermName { get; set; } = string.Empty;
    public int TotalCourses { get; set; }
    public int TotalCredits { get; set; }
    public decimal AverageScore { get; set; }
    public decimal SemesterGpa { get; set; }
    public string SemesterGrade { get; set; } = string.Empty;
    public string PublicationStatus { get; set; } = "Published";
    public IReadOnlyList<StudentMarkViewModel> Marks { get; set; } = [];
}
