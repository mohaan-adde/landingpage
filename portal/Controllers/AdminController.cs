using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using portal.Data;
using portal.Models;

namespace portal.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController(
    PortalDbContext dbContext,
    UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index()
    {
        var viewModel = new AdminDashboardViewModel
        {
            Message = TempData["AdminMessage"] as string,
            MessageType = TempData["AdminMessageType"] as string ?? "info",
            Classes = await dbContext.Classes
                .AsNoTracking()
                .OrderBy(item => item.Name)
                .Select(item => new SelectListItem(item.Name, item.Id.ToString()))
                .ToListAsync(),
            Subjects = await dbContext.Subjects
                .AsNoTracking()
                .OrderBy(item => item.Code)
                .Select(item => new SelectListItem($"{item.Code} — {item.Name}", item.Id.ToString()))
                .ToListAsync(),
            SubjectList = await dbContext.Subjects
                .AsNoTracking()
                .OrderBy(item => item.Code)
                .Select(item => new SubjectItemViewModel
                {
                    Id = item.Id,
                    Code = item.Code,
                    Name = item.Name
                })
                .ToListAsync(),
            Terms = await dbContext.AcademicTerms
                .AsNoTracking()
                .OrderByDescending(item => item.StartsOn)
                .Select(item => new SelectListItem(item.Name, item.Id.ToString()))
                .ToListAsync(),
            Assessments = await dbContext.Assessments
                .AsNoTracking()
                .Include(item => item.Subject)
                .Include(item => item.SchoolClass)
                .OrderByDescending(item => item.AssessmentDate)
                .Select(item => new SelectListItem(
                    $"{item.Name} — {item.Subject.Name} ({item.SchoolClass.Name})",
                    item.Id.ToString()))
                .ToListAsync(),
            Students = await dbContext.Students
                .AsNoTracking()
                .Include(item => item.User)
                .OrderBy(item => item.StudentNumber)
                .Select(item => new SelectListItem(
                    $"{item.StudentNumber} — {item.User.FullName}",
                    item.Id.ToString()))
                .ToListAsync(),
            StudentRows = await dbContext.Students
                .AsNoTracking()
                .Include(item => item.User)
                .Include(item => item.Class)
                .Include(item => item.Marks)
                .OrderBy(item => item.StudentNumber)
                .Select(item => new AdminStudentRow
                {
                    Id = item.Id,
                    UserId = item.UserId,
                    StudentNumber = item.StudentNumber,
                    Name = item.User.FullName,
                    UserName = item.User.UserName ?? string.Empty,
                    ClassName = item.Class.Name,
                    TotalMarks = item.Marks.Count
                })
                .ToListAsync(),
            AssessmentRows = await dbContext.Assessments
                .AsNoTracking()
                .Include(item => item.Subject)
                .Include(item => item.SchoolClass)
                .Include(item => item.AcademicTerm)
                .OrderByDescending(item => item.AssessmentDate)
                .Select(item => new AdminAssessmentRow
                {
                    Id = item.Id,
                    Name = item.Name,
                    ClassName = item.SchoolClass.Name,
                    SubjectName = item.Subject.Name,
                    TermName = item.AcademicTerm.Name,
                    MaxScore = item.MaxScore,
                    AssessmentDate = item.AssessmentDate
                })
                .ToListAsync(),
            MarkRows = await dbContext.Marks
                .AsNoTracking()
                .Include(item => item.Student)
                .ThenInclude(item => item.User)
                .Include(item => item.Assessment)
                .ThenInclude(item => item.Subject)
                .Include(item => item.Assessment)
                .ThenInclude(item => item.AcademicTerm)
                .OrderByDescending(item => item.EnteredAtUtc)
                .Select(item => new AdminMarkRow
                {
                    Id = item.Id,
                    StudentNumber = item.Student.StudentNumber,
                    StudentName = item.Student.User.FullName,
                    AssessmentName = item.Assessment.Name,
                    SubjectName = item.Assessment.Subject.Name,
                    TermName = item.Assessment.AcademicTerm.Name,
                    Score = item.Score,
                    MaxScore = item.Assessment.MaxScore
                })
                .ToListAsync()
        };

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> GetStudentSemesterMarks(int studentId, int termId)
    {
        var student = await dbContext.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.Id == studentId);

        if (student is null)
        {
            return NotFound(new { message = "Student not found." });
        }

        var term = await dbContext.AcademicTerms
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == termId);

        if (term is null)
        {
            return NotFound(new { message = "Academic semester not found." });
        }

        var allSubjects = await dbContext.Subjects
            .AsNoTracking()
            .OrderBy(s => s.Code)
            .Select(s => new { s.Id, s.Code, s.Name })
            .ToListAsync();

        var existingMarks = await dbContext.Marks
            .AsNoTracking()
            .Where(m => m.StudentId == studentId && m.Assessment.AcademicTermId == termId)
            .Include(m => m.Assessment)
            .ToListAsync();

        var markDict = existingMarks.ToDictionary(m => m.Assessment.SubjectId, m => m.Score);

        var subjectsWithScores = allSubjects.Select(s => new
        {
            subjectId = s.Id,
            code = s.Code,
            name = s.Name,
            score = markDict.TryGetValue(s.Id, out var score) ? (decimal?)score : null,
            grade = markDict.TryGetValue(s.Id, out var sc) ? StudentMarksViewModel.CalculateGrade(sc) : ""
        }).ToList();

        var recordedScores = existingMarks.Select(m => m.Score).ToList();
        var average = recordedScores.Count > 0 ? Math.Round(recordedScores.Average(), 3) : 0;
        var overallGrade = recordedScores.Count > 0 ? StudentMarksViewModel.CalculateGrade(average) : "-";

        return Json(new
        {
            studentName = student.User.FullName,
            studentNumber = student.StudentNumber,
            className = student.Class.Name,
            termName = term.Name,
            subjects = subjectsWithScores,
            totalAverage = average,
            doneUnits = recordedScores.Count,
            overallGrade = overallGrade
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSemesterMarks(SaveSemesterMarksViewModel model)
    {
        if (model.StudentId <= 0 || model.AcademicTermId <= 0)
        {
            return SetMessageAndReturn("Please select both a student and an academic semester.", "danger");
        }

        var student = await dbContext.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == model.StudentId);

        if (student is null)
        {
            return SetMessageAndReturn("Student not found.", "danger");
        }

        var term = await dbContext.AcademicTerms.FirstOrDefaultAsync(t => t.Id == model.AcademicTermId);
        if (term is null)
        {
            return SetMessageAndReturn("Academic semester not found.", "danger");
        }

        var adminUserId = userManager.GetUserId(User);
        if (adminUserId is null)
        {
            return Challenge();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        var savedCount = 0;
        var validScores = new List<decimal>();

        foreach (var item in model.Marks)
        {
            if (item.Score.HasValue)
            {
                var score = Math.Clamp(item.Score.Value, 0, 100);
                validScores.Add(score);

                // Find or create Assessment for this class, subject, and term
                var assessment = await dbContext.Assessments.FirstOrDefaultAsync(a =>
                    a.SchoolClassId == student.ClassId &&
                    a.SubjectId == item.SubjectId &&
                    a.AcademicTermId == model.AcademicTermId);

                if (assessment is null)
                {
                    assessment = new Assessment
                    {
                        Name = "Semester Final",
                        SchoolClassId = student.ClassId,
                        SubjectId = item.SubjectId,
                        AcademicTermId = model.AcademicTermId,
                        MaxScore = 100,
                        AssessmentDate = DateOnly.FromDateTime(DateTime.UtcNow)
                    };
                    dbContext.Assessments.Add(assessment);
                    await dbContext.SaveChangesAsync();
                }

                // Find existing mark or add new
                var mark = await dbContext.Marks.FirstOrDefaultAsync(m =>
                    m.StudentId == student.Id &&
                    m.AssessmentId == assessment.Id);

                if (mark is null)
                {
                    mark = new Mark
                    {
                        StudentId = student.Id,
                        AssessmentId = assessment.Id,
                        Score = score,
                        EnteredByUserId = adminUserId,
                        EnteredAtUtc = DateTime.UtcNow
                    };
                    dbContext.Marks.Add(mark);
                }
                else
                {
                    mark.Score = score;
                    mark.EnteredByUserId = adminUserId;
                    mark.EnteredAtUtc = DateTime.UtcNow;
                }

                savedCount++;
            }
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        if (validScores.Count > 0)
        {
            var avg = Math.Round(validScores.Average(), 3);
            var overallGrade = StudentMarksViewModel.CalculateGrade(avg);
            return SetMessageAndReturn($"Semester marks saved for {student.User.FullName} ({term.Name})! Units: {savedCount}, Average: {avg}, Overall Grade: {overallGrade}", "success");
        }

        return SetMessageAndReturn($"Marks saved successfully for {student.User.FullName}.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddClass(AddClassViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return SetMessageAndReturn("Please provide a valid class name.", "danger");
        }

        var name = model.Name.Trim();
        if (await dbContext.Classes.AnyAsync(item => item.Name == name))
        {
            return SetMessageAndReturn("A class with this name already exists.", "warning");
        }

        dbContext.Classes.Add(new SchoolClass { Name = name });
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn($"Class '{name}' added successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteClass(int classId)
    {
        var schoolClass = await dbContext.Classes
            .Include(c => c.Students)
            .Include(c => c.Assessments)
            .FirstOrDefaultAsync(c => c.Id == classId);

        if (schoolClass is null)
        {
            return SetMessageAndReturn("Class not found.", "danger");
        }

        if (schoolClass.Students.Any() || schoolClass.Assessments.Any())
        {
            return SetMessageAndReturn("Cannot delete class with enrolled students or assessments.", "warning");
        }

        dbContext.Classes.Remove(schoolClass);
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn($"Class '{schoolClass.Name}' deleted successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSubject(AddSubjectViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return SetMessageAndReturn("Please provide a valid subject code and name.", "danger");
        }

        var code = model.Code.Trim().ToUpperInvariant();
        if (await dbContext.Subjects.AnyAsync(item => item.Code == code))
        {
            return SetMessageAndReturn("A subject with this code already exists.", "warning");
        }

        dbContext.Subjects.Add(new Subject { Code = code, Name = model.Name.Trim() });
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn($"Subject '{model.Name.Trim()}' ({code}) added successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSubject(int subjectId)
    {
        var subject = await dbContext.Subjects
            .Include(s => s.Assessments)
            .FirstOrDefaultAsync(s => s.Id == subjectId);

        if (subject is null)
        {
            return SetMessageAndReturn("Subject not found.", "danger");
        }

        if (subject.Assessments.Any())
        {
            return SetMessageAndReturn("Cannot delete subject associated with assessments.", "warning");
        }

        dbContext.Subjects.Remove(subject);
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn($"Subject '{subject.Name}' deleted successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTerm(AddTermViewModel model)
    {
        if (!ModelState.IsValid || model.StartsOn == default ||
            model.EndsOn == default || model.EndsOn < model.StartsOn)
        {
            return SetMessageAndReturn("Invalid term dates. End date must be on or after start date.", "danger");
        }

        var name = model.Name.Trim();
        if (await dbContext.AcademicTerms.AnyAsync(item => item.Name == name))
        {
            return SetMessageAndReturn("A term with this name already exists.", "warning");
        }

        dbContext.AcademicTerms.Add(new AcademicTerm
        {
            Name = name,
            StartsOn = model.StartsOn,
            EndsOn = model.EndsOn
        });
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn($"Academic term '{name}' added successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAssessment(AddAssessmentViewModel model)
    {
        if (!ModelState.IsValid || model.MaxScore <= 0 ||
            model.AssessmentDate == default ||
            !await dbContext.Classes.AnyAsync(item => item.Id == model.SchoolClassId) ||
            !await dbContext.Subjects.AnyAsync(item => item.Id == model.SubjectId) ||
            !await dbContext.AcademicTerms.AnyAsync(item => item.Id == model.AcademicTermId))
        {
            return SetMessageAndReturn("Please check assessment details, class, subject, and term selections.", "danger");
        }

        dbContext.Assessments.Add(new Assessment
        {
            Name = model.Name.Trim(),
            SchoolClassId = model.SchoolClassId,
            SubjectId = model.SubjectId,
            AcademicTermId = model.AcademicTermId,
            MaxScore = model.MaxScore,
            AssessmentDate = model.AssessmentDate
        });
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn($"Assessment '{model.Name.Trim()}' created successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStudent(AddStudentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var errors = string.Join(", ", ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(e => !string.IsNullOrWhiteSpace(e)));
            return SetMessageAndReturn($"Invalid input: {errors}", "danger");
        }

        if (model.ClassId <= 0 || !await dbContext.Classes.AnyAsync(item => item.Id == model.ClassId))
        {
            return SetMessageAndReturn("Please select a valid class from the dropdown.", "warning");
        }

        var userName = model.UserName.Trim();
        var studentNumber = model.StudentNumber.Trim();
        if (await userManager.FindByNameAsync(userName) is not null)
        {
            return SetMessageAndReturn($"Username '{userName}' is already taken. Please choose another username.", "warning");
        }

        if (await dbContext.Students.AnyAsync(item => item.StudentNumber == studentNumber))
        {
            return SetMessageAndReturn($"Student ID '{studentNumber}' is already registered in the system.", "warning");
        }

        var studentUser = new ApplicationUser
        {
            UserName = userName,
            FullName = model.FullName.Trim()
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var createResult = await userManager.CreateAsync(studentUser, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            var err = string.Join(", ", createResult.Errors.Select(e => e.Description));
            return SetMessageAndReturn($"Could not create user account: {err}", "danger");
        }

        var roleResult = await userManager.AddToRoleAsync(studentUser, "Student");
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            var err = string.Join(", ", roleResult.Errors.Select(e => e.Description));
            return SetMessageAndReturn($"Could not assign student role: {err}", "danger");
        }

        dbContext.Students.Add(new Student
        {
            UserId = studentUser.Id,
            StudentNumber = studentNumber,
            ClassId = model.ClassId
        });

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return SetMessageAndReturn($"Student '{model.FullName.Trim()}' (ID: {studentNumber}) successfully registered!", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStudent(int studentId)
    {
        var student = await dbContext.Students
            .Include(s => s.Marks)
            .FirstOrDefaultAsync(s => s.Id == studentId);

        if (student is null)
        {
            return SetMessageAndReturn("Student record not found.", "danger");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        // Remove student marks first
        dbContext.Marks.RemoveRange(student.Marks);

        // Remove student entity
        var userId = student.UserId;
        dbContext.Students.Remove(student);
        await dbContext.SaveChangesAsync();

        // Remove identity user account
        var user = await userManager.FindByIdAsync(userId);
        if (user is not null)
        {
            var deleteResult = await userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
            {
                await transaction.RollbackAsync();
                return SetMessageAndReturn("Could not delete associated user account.", "danger");
            }
        }

        await transaction.CommitAsync();
        return SetMessageAndReturn("Student record and user account removed successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetStudentPassword(ResetStudentPasswordViewModel model)
    {
        if (!ModelState.IsValid || model.StudentId <= 0 || string.IsNullOrWhiteSpace(model.NewPassword))
        {
            return SetMessageAndReturn("Password must be at least 6 characters.", "danger");
        }

        var student = await dbContext.Students.FirstOrDefaultAsync(s => s.Id == model.StudentId);
        if (student is null)
        {
            return SetMessageAndReturn("Student record not found.", "danger");
        }

        var user = await userManager.FindByIdAsync(student.UserId);
        if (user is null)
        {
            return SetMessageAndReturn("User account not found.", "danger");
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var result = await userManager.ResetPasswordAsync(user, token, model.NewPassword);
        if (!result.Succeeded)
        {
            var err = string.Join(", ", result.Errors.Select(e => e.Description));
            return SetMessageAndReturn($"Password reset failed: {err}", "danger");
        }

        return SetMessageAndReturn($"Password updated successfully for {user.UserName}.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateMark(UpdateMarkViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return SetMessageAndReturn("Please provide a valid score.", "danger");
        }

        var mark = await dbContext.Marks
            .Include(item => item.Assessment)
            .FirstOrDefaultAsync(item => item.Id == model.MarkId);
        if (mark is null)
        {
            return SetMessageAndReturn("Mark record not found.", "danger");
        }

        if (model.Score > mark.Assessment.MaxScore)
        {
            return SetMessageAndReturn($"Score cannot exceed the maximum score of {mark.Assessment.MaxScore}.", "danger");
        }

        var adminUserId = userManager.GetUserId(User);
        if (adminUserId is null)
        {
            return Challenge();
        }

        mark.Score = model.Score;
        mark.EnteredByUserId = adminUserId;
        mark.EnteredAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn("Mark updated successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMark(int markId)
    {
        var mark = await dbContext.Marks.FirstOrDefaultAsync(m => m.Id == markId);
        if (mark is null)
        {
            return SetMessageAndReturn("Mark record not found.", "danger");
        }

        dbContext.Marks.Remove(mark);
        await dbContext.SaveChangesAsync();
        return SetMessageAndReturn("Mark deleted successfully.", "success");
    }

    private IActionResult SetMessageAndReturn(string message, string type = "info")
    {
        TempData["AdminMessage"] = message;
        TempData["AdminMessageType"] = type;
        return RedirectToAction(nameof(Index));
    }
}
