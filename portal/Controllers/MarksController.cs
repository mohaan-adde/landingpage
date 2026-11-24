using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using portal.Data;
using portal.Models;

namespace portal.Controllers;

[Authorize(Roles = "Student")]
public class MarksController(
    PortalDbContext dbContext,
    UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index(int? termId = null)
    {
        var userId = userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var student = await dbContext.Students
            .AsNoTracking()
            .Include(item => item.User)
            .Include(item => item.Class)
            .FirstOrDefaultAsync(item => item.UserId == userId);

        if (student is null)
        {
            return View(new StudentMarksViewModel());
        }

        // Fetch all academic terms
        var allTerms = await dbContext.AcademicTerms
            .AsNoTracking()
            .OrderByDescending(t => t.StartsOn)
            .ToListAsync();

        // Check if student has marks in any term
        var termsWithStudentMarks = await dbContext.Marks
            .Where(m => m.StudentId == student.Id)
            .Select(m => m.Assessment.AcademicTermId)
            .Distinct()
            .ToListAsync();

        // Determine default term: either explicit param, or latest term with student marks, or first term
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
            .Where(mark => mark.StudentId == student.Id);

        if (selectedId > 0)
        {
            marksQuery = marksQuery.Where(mark => mark.Assessment.AcademicTermId == selectedId);
        }

        var marksRaw = await marksQuery
            .OrderBy(mark => mark.Assessment.Subject.Name)
            .Select(mark => new
            {
                Subject = mark.Assessment.Subject.Name,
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
                Subject = m.Subject,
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
            SelectedTermId = selectedId,
            SelectedTermName = selectedTerm?.Name ?? (allTerms.FirstOrDefault()?.Name ?? "Semester"),
            AvailableTerms = availableTermItems,
            Marks = marks
        });
    }
}
