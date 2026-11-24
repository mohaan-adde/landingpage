using Microsoft.AspNetCore.Mvc.Rendering;

namespace portal.Models;

public class StudentMarksViewModel
{
    public string StudentName { get; set; } = string.Empty;
    public string StudentNumber { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public int? SelectedTermId { get; set; }
    public string SelectedTermName { get; set; } = string.Empty;
    public IReadOnlyList<SelectListItem> AvailableTerms { get; set; } = [];
    public IReadOnlyList<StudentMarkViewModel> Marks { get; set; } = [];

    public int DoneUnits => Marks.Count;
    public decimal TotalAverageMarks => Marks.Count > 0 ? Math.Round(Marks.Average(m => m.Score), 3) : 0;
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
}

public class StudentMarkViewModel
{
    public int UnitNumber { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Assessment { get; set; } = string.Empty;
    public string Term { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public decimal MaxScore { get; set; } = 100;
    public DateOnly AssessmentDate { get; set; }

    public decimal Percentage => MaxScore > 0 ? Math.Round((Score / MaxScore) * 100, 1) : 0;
    public string Grade => StudentMarksViewModel.CalculateGrade(Score);
}
