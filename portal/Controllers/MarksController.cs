using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using portal.Data;
using portal.Models;
using portal.Services;

namespace portal.Controllers;

[Authorize(Roles = "Student")]
public class MarksController(
    PortalDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IPdfExportService pdfExportService,
    IWebHostEnvironment environment) : Controller
{
    // 1. Student Main Dashboard
    public async Task<IActionResult> Dashboard()
    {
        var student = await GetCurrentStudentAsync();
        if (student is null)
        {
            return View(new StudentDashboardViewModel());
        }

        // Only published marks are visible to student
        var publishedMarks = await dbContext.Marks
            .AsNoTracking()
            .Where(m => m.StudentId == student.Id && m.IsPublished && m.Assessment.IsPublished)
            .Include(m => m.Assessment)
                .ThenInclude(a => a.Subject)
            .Include(m => m.Assessment)
                .ThenInclude(a => a.AcademicTerm)
            .ToListAsync();

        var allTerms = await dbContext.AcademicTerms
            .AsNoTracking()
            .OrderByDescending(t => t.StartsOn)
            .ToListAsync();

        var summaries = new List<SemesterHistoryItem>();
        foreach (var term in allTerms)
        {
            var termMarks = publishedMarks
                .Where(m => m.Assessment.AcademicTermId == term.Id)
                .Select((m, idx) => new StudentMarkViewModel
                {
                    UnitNumber = idx + 1,
                    CourseCode = m.Assessment.Subject.Code,
                    Subject = m.Assessment.Subject.Name,
                    Assessment = m.Assessment.Name,
                    Term = term.Name,
                    CreditHours = m.Assessment.Subject.CreditHours > 0 ? m.Assessment.Subject.CreditHours : 3,
                    Score = m.Score,
                    MaxScore = m.Assessment.MaxScore,
                    AssessmentDate = m.Assessment.AssessmentDate
                })
                .ToList();

            if (termMarks.Count > 0)
            {
                var avg = Math.Round(termMarks.Average(x => x.Score), 3);
                var gpa = StudentMarksViewModel.CalculateGpa(termMarks);
                summaries.Add(new SemesterHistoryItem
                {
                    TermId = term.Id,
                    TermName = term.Name,
                    TotalCourses = termMarks.Count,
                    TotalCredits = termMarks.Sum(x => x.CreditHours),
                    AverageScore = avg,
                    SemesterGpa = gpa,
                    SemesterGrade = StudentMarksViewModel.CalculateGrade(avg),
                    PublicationStatus = "Published",
                    Marks = termMarks
                });
            }
        }

        var completedUnits = publishedMarks.Count;
        var totalCredits = publishedMarks.Sum(m => m.Assessment.Subject.CreditHours > 0 ? m.Assessment.Subject.CreditHours : 3);
        var overallAvg = completedUnits > 0 ? Math.Round(publishedMarks.Average(m => m.Score), 3) : 0;
        var allViewModels = publishedMarks.Select(m => new StudentMarkViewModel
        {
            CourseCode = m.Assessment.Subject.Code,
            Subject = m.Assessment.Subject.Name,
            CreditHours = m.Assessment.Subject.CreditHours > 0 ? m.Assessment.Subject.CreditHours : 3,
            Score = m.Score,
            MaxScore = m.Assessment.MaxScore
        }).ToList();
        var overallCgpa = StudentMarksViewModel.CalculateGpa(allViewModels);

        var latestSemester = summaries.FirstOrDefault();

        var recentMarks = latestSemester?.Marks ?? [];

        return View(new StudentDashboardViewModel
        {
            StudentName = student.User.FullName,
            StudentNumber = student.StudentNumber,
            ClassName = student.Class?.Name ?? "N/A",
            FacultyName = string.IsNullOrWhiteSpace(student.FacultyName) ? "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY" : student.FacultyName,
            DepartmentName = string.IsNullOrWhiteSpace(student.DepartmentName) ? "IT" : student.DepartmentName,
            IntakeYear = string.IsNullOrWhiteSpace(student.IntakeYear) ? "2024" : student.IntakeYear,
            AcademicLevel = string.IsNullOrWhiteSpace(student.AcademicLevel) ? "Year Three" : student.AcademicLevel,
            CurrentSemester = latestSemester?.TermName ?? (allTerms.FirstOrDefault()?.Name ?? "Semester"),
            CompletedCourses = completedUnits,
            TotalCreditHours = totalCredits,
            OverallAverageMarks = overallAvg,
            OverallCgpa = overallCgpa,
            OverallGrade = StudentMarksViewModel.CalculateGrade(overallAvg),
            LatestSemesterName = latestSemester?.TermName ?? "N/A",
            LatestSemesterGpa = latestSemester?.SemesterGpa ?? 0,
            LatestSemesterAverage = latestSemester?.AverageScore ?? 0,
            LatestSemesterGrade = latestSemester?.SemesterGrade ?? "N/A",
            LatestPublicationStatus = "Published",
            RecentMarks = recentMarks,
            SemesterSummaries = summaries
        });
    }

    // 2. Exam Results Page (Matching Exact University Screenshot)
    public async Task<IActionResult> Index(int? termId = null)
    {
        var student = await GetCurrentStudentAsync();
        if (student is null)
        {
            return View(new StudentMarksViewModel());
        }

        var allTerms = await dbContext.AcademicTerms
            .AsNoTracking()
            .OrderByDescending(t => t.StartsOn)
            .ToListAsync();

        var termsWithStudentMarks = await dbContext.Marks
            .Where(m => m.StudentId == student.Id && m.IsPublished && m.Assessment.IsPublished)
            .Select(m => m.Assessment.AcademicTermId)
            .Distinct()
            .ToListAsync();

        int selectedId = termId ?? termsWithStudentMarks.FirstOrDefault();
        if (selectedId == 0 && allTerms.Count > 0)
        {
            selectedId = allTerms[0].Id;
        }

        var selectedTerm = allTerms.FirstOrDefault(t => t.Id == selectedId);

        var availableTermItems = allTerms
            .Select(t => new SelectListItem(t.Name, t.Id.ToString(), t.Id == selectedId))
            .ToList();

        var marksQuery = dbContext.Marks
            .AsNoTracking()
            .Where(mark => mark.StudentId == student.Id && mark.IsPublished && mark.Assessment.IsPublished);

        if (selectedId > 0)
        {
            marksQuery = marksQuery.Where(mark => mark.Assessment.AcademicTermId == selectedId);
        }

        var marksRaw = await marksQuery
            .OrderBy(mark => mark.Assessment.Subject.Name)
            .Select(mark => new
            {
                Code = mark.Assessment.Subject.Code,
                Subject = mark.Assessment.Subject.Name,
                Credit = mark.Assessment.Subject.CreditHours,
                Assessment = mark.Assessment.Name,
                Term = mark.Assessment.AcademicTerm.Name,
                Score = mark.Score,
                MaxScore = mark.Assessment.MaxScore,
                AssessmentDate = mark.Assessment.AssessmentDate
            })
            .ToListAsync();

        var marks = marksRaw
            .Select((m, index) => new StudentMarkViewModel
            {
                UnitNumber = index + 1,
                CourseCode = m.Code,
                Subject = m.Subject,
                CreditHours = m.Credit > 0 ? m.Credit : 3,
                Assessment = m.Assessment,
                Term = m.Term,
                Score = m.Score,
                MaxScore = m.MaxScore,
                AssessmentDate = m.AssessmentDate
            })
            .ToList();

        return View(new StudentMarksViewModel
        {
            StudentName = student.User.FullName,
            StudentNumber = student.StudentNumber,
            ClassName = student.Class?.Name ?? "N/A",
            FacultyName = string.IsNullOrWhiteSpace(student.FacultyName) ? "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY" : student.FacultyName,
            DepartmentName = string.IsNullOrWhiteSpace(student.DepartmentName) ? "IT" : student.DepartmentName,
            IntakeYear = string.IsNullOrWhiteSpace(student.IntakeYear) ? "2024" : student.IntakeYear,
            AcademicLevel = string.IsNullOrWhiteSpace(student.AcademicLevel) ? "Year Three" : student.AcademicLevel,
            SelectedTermId = selectedId,
            SelectedTermName = selectedTerm?.Name ?? (allTerms.FirstOrDefault()?.Name ?? "Semester"),
            AvailableTerms = availableTermItems,
            Marks = marks
        });
    }

    // 3. Academic History Page
    public async Task<IActionResult> History()
    {
        var student = await GetCurrentStudentAsync();
        if (student is null)
        {
            return View(new AcademicHistoryViewModel());
        }

        var publishedMarks = await dbContext.Marks
            .AsNoTracking()
            .Where(m => m.StudentId == student.Id && m.IsPublished && m.Assessment.IsPublished)
            .Include(m => m.Assessment)
                .ThenInclude(a => a.Subject)
            .Include(m => m.Assessment)
                .ThenInclude(a => a.AcademicTerm)
            .ToListAsync();

        var allTerms = await dbContext.AcademicTerms
            .AsNoTracking()
            .OrderBy(t => t.StartsOn)
            .ToListAsync();

        var summaries = new List<SemesterHistoryItem>();
        foreach (var term in allTerms)
        {
            var termMarks = publishedMarks
                .Where(m => m.Assessment.AcademicTermId == term.Id)
                .Select((m, idx) => new StudentMarkViewModel
                {
                    UnitNumber = idx + 1,
                    CourseCode = m.Assessment.Subject.Code,
                    Subject = m.Assessment.Subject.Name,
                    Assessment = m.Assessment.Name,
                    Term = term.Name,
                    CreditHours = m.Assessment.Subject.CreditHours > 0 ? m.Assessment.Subject.CreditHours : 3,
                    Score = m.Score,
                    MaxScore = m.Assessment.MaxScore,
                    AssessmentDate = m.Assessment.AssessmentDate
                })
                .ToList();

            if (termMarks.Count > 0)
            {
                var avg = Math.Round(termMarks.Average(x => x.Score), 3);
                var gpa = StudentMarksViewModel.CalculateGpa(termMarks);
                summaries.Add(new SemesterHistoryItem
                {
                    TermId = term.Id,
                    TermName = term.Name,
                    TotalCourses = termMarks.Count,
                    TotalCredits = termMarks.Sum(x => x.CreditHours),
                    AverageScore = avg,
                    SemesterGpa = gpa,
                    SemesterGrade = StudentMarksViewModel.CalculateGrade(avg),
                    PublicationStatus = "Published",
                    Marks = termMarks
                });
            }
        }

        var totalCredits = publishedMarks.Sum(m => m.Assessment.Subject.CreditHours > 0 ? m.Assessment.Subject.CreditHours : 3);
        var overallAvg = publishedMarks.Count > 0 ? Math.Round(publishedMarks.Average(m => m.Score), 3) : 0;
        var allViewModels = publishedMarks.Select(m => new StudentMarkViewModel
        {
            CourseCode = m.Assessment.Subject.Code,
            Subject = m.Assessment.Subject.Name,
            CreditHours = m.Assessment.Subject.CreditHours > 0 ? m.Assessment.Subject.CreditHours : 3,
            Score = m.Score,
            MaxScore = m.Assessment.MaxScore
        }).ToList();
        var overallCgpa = StudentMarksViewModel.CalculateGpa(allViewModels);

        return View(new AcademicHistoryViewModel
        {
            StudentName = student.User.FullName,
            StudentNumber = student.StudentNumber,
            ClassName = student.Class?.Name ?? "N/A",
            FacultyName = string.IsNullOrWhiteSpace(student.FacultyName) ? "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY" : student.FacultyName,
            DepartmentName = string.IsNullOrWhiteSpace(student.DepartmentName) ? "IT" : student.DepartmentName,
            IntakeYear = string.IsNullOrWhiteSpace(student.IntakeYear) ? "2024" : student.IntakeYear,
            AcademicLevel = string.IsNullOrWhiteSpace(student.AcademicLevel) ? "Year Three" : student.AcademicLevel,
            OverallAverage = overallAvg,
            OverallCgpa = overallCgpa,
            TotalCompletedCredits = totalCredits,
            Semesters = summaries
        });
    }

    // 4. Download PDF Examination Results
    public async Task<IActionResult> DownloadPdf(int? termId = null)
    {
        var student = await GetCurrentStudentAsync();
        if (student is null)
        {
            return Forbid();
        }

        var allTerms = await dbContext.AcademicTerms.AsNoTracking().OrderByDescending(t => t.StartsOn).ToListAsync();
        int selectedId = termId ?? (allTerms.FirstOrDefault()?.Id ?? 0);
        var selectedTerm = allTerms.FirstOrDefault(t => t.Id == selectedId);

        var marksRaw = await dbContext.Marks
            .AsNoTracking()
            .Where(m => m.StudentId == student.Id && m.IsPublished && m.Assessment.IsPublished && m.Assessment.AcademicTermId == selectedId)
            .OrderBy(m => m.Assessment.Subject.Name)
            .Select(m => new StudentMarkViewModel
            {
                CourseCode = m.Assessment.Subject.Code,
                Subject = m.Assessment.Subject.Name,
                CreditHours = m.Assessment.Subject.CreditHours > 0 ? m.Assessment.Subject.CreditHours : 3,
                Score = m.Score,
                MaxScore = m.Assessment.MaxScore,
                Term = m.Assessment.AcademicTerm.Name
            })
            .ToListAsync();

        for (int i = 0; i < marksRaw.Count; i++)
        {
            marksRaw[i].UnitNumber = i + 1;
        }

        var model = new StudentMarksViewModel
        {
            StudentName = student.User.FullName,
            StudentNumber = student.StudentNumber,
            ClassName = student.Class?.Name ?? "N/A",
            FacultyName = string.IsNullOrWhiteSpace(student.FacultyName) ? "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY" : student.FacultyName,
            DepartmentName = string.IsNullOrWhiteSpace(student.DepartmentName) ? "IT" : student.DepartmentName,
            IntakeYear = string.IsNullOrWhiteSpace(student.IntakeYear) ? "2024" : student.IntakeYear,
            AcademicLevel = string.IsNullOrWhiteSpace(student.AcademicLevel) ? "Year Three" : student.AcademicLevel,
            SelectedTermId = selectedId,
            SelectedTermName = selectedTerm?.Name ?? "Semester",
            Marks = marksRaw
        };

        var logoPath = Path.Combine(environment.WebRootPath, "images", "gsu-logo.png");
        var pdfBytes = pdfExportService.GenerateSemesterResultPdf(model, logoPath);

        var sanitizedTerm = (selectedTerm?.Name ?? "Semester").Replace(":", "-").Replace(" ", "_");
        var fileName = $"GSU_Results_{student.StudentNumber}_{sanitizedTerm}.pdf";

        return File(pdfBytes, "application/pdf", fileName);
    }

    private async Task<Student?> GetCurrentStudentAsync()
    {
        var userId = userManager.GetUserId(User);
        if (userId is null) return null;

        return await dbContext.Students
            .AsNoTracking()
            .Include(item => item.User)
            .Include(item => item.Class)
            .FirstOrDefaultAsync(item => item.UserId == userId);
    }
}
