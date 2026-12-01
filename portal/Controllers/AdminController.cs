using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using portal.Data;
using portal.Models;
using portal.Services;

namespace portal.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController(
    PortalDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IAuditLogService auditLogService) : Controller
{
    public async Task<IActionResult> Index(int? studentId = null, int? termId = null)
    {
        var auditLogs = await dbContext.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(25)
            .ToListAsync();

        var viewModel = new AdminDashboardViewModel
        {
            Message = TempData["AdminMessage"] as string,
            MessageType = TempData["AdminMessageType"] as string ?? "info",
            Subjects = await dbContext.Subjects
                .AsNoTracking()
                .OrderBy(item => item.Code)
                .Select(item => new SelectListItem($"{item.Code} — {item.Name} ({item.CreditHours} Credits)", item.Id.ToString()))
                .ToListAsync(),
            SubjectList = await dbContext.Subjects
                .AsNoTracking()
                .OrderBy(item => item.Code)
                .Select(item => new SubjectItemViewModel
                {
                    Id = item.Id,
                    Code = item.Code,
                    Name = item.Name,
                    CreditHours = item.CreditHours
                })
                .ToListAsync(),
            Terms = await dbContext.AcademicTerms
                .AsNoTracking()
                .OrderBy(item => item.StartsOn)
                .Select(item => new SelectListItem(item.Name, item.Id.ToString()))
                .ToListAsync(),
            Assessments = await dbContext.Assessments
                .AsNoTracking()
                .Include(item => item.Subject)
                .OrderByDescending(item => item.AssessmentDate)
                .Select(item => new SelectListItem(
                    $"{item.Name} — {item.Subject.Name}",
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
                .Include(item => item.Semester)
                .Include(item => item.Marks)
                .OrderBy(item => item.StudentNumber)
                .Select(item => new AdminStudentRow
                {
                    Id = item.Id,
                    UserId = item.UserId,
                    StudentNumber = item.StudentNumber,
                    Name = item.User.FullName,
                    UserName = item.User.UserName ?? string.Empty,
                    SemesterId = item.SemesterId,
                    SemesterName = item.Semester.Name,
                    FacultyName = item.FacultyName,
                    DepartmentName = item.DepartmentName,
                    IntakeYear = item.IntakeYear,
                    AcademicLevel = item.AcademicLevel,
                    TotalMarks = item.Marks.Count
                })
                .ToListAsync(),
            AssessmentRows = await dbContext.Assessments
                .AsNoTracking()
                .Include(item => item.Subject)
                .Include(item => item.AcademicTerm)
                .OrderByDescending(item => item.AssessmentDate)
                .Select(item => new AdminAssessmentRow
                {
                    Id = item.Id,
                    Name = item.Name,
                    SubjectName = item.Subject.Name,
                    TermName = item.AcademicTerm.Name,
                    MaxScore = item.MaxScore,
                    AssessmentDate = item.AssessmentDate,
                    IsPublished = item.IsPublished,
                    Status = item.Status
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
                    MaxScore = item.Assessment.MaxScore,
                    IsPublished = item.IsPublished
                })
                .ToListAsync(),
            RecentAuditLogs = auditLogs,
            FocusStudentId = studentId,
            FocusTermId = termId
        };

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> GetStudentSemesterMarks(int studentId, int termId)
    {
        var term = await dbContext.AcademicTerms
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == termId);

        if (term is null)
        {
            return NotFound(new { message = "Academic semester not found." });
        }

        Student? student = null;
        if (studentId > 0)
        {
            student = await dbContext.Students
                .AsNoTracking()
                .Include(s => s.User)
                .Include(s => s.Semester)
                .FirstOrDefaultAsync(s => s.Id == studentId);

            if (student is null)
            {
                return NotFound(new { message = "Student not found." });
            }
        }

        var semesterSubjects = await dbContext.Assessments
            .AsNoTracking()
            .Where(a => a.AcademicTermId == termId)
            .OrderBy(a => a.Subject.Code)
            .Select(a => new
            {
                a.Subject.Id,
                a.Subject.Code,
                a.Subject.Name,
                a.Subject.CreditHours
            })
            .ToListAsync();

        var existingMarks = studentId > 0
            ? await dbContext.Marks
                .AsNoTracking()
                .Where(m => m.StudentId == studentId && m.Assessment.AcademicTermId == termId)
                .Include(m => m.Assessment)
                .ToListAsync()
            : [];

        var markDict = existingMarks.ToDictionary(m => m.Assessment.SubjectId, m => m.Score);

        var subjectsWithScores = semesterSubjects.Select(s => new
        {
            subjectId = s.Id,
            code = s.Code,
            name = s.Name,
            creditHours = s.CreditHours,
            score = markDict.TryGetValue(s.Id, out var score) ? (decimal?)score : null,
            grade = markDict.TryGetValue(s.Id, out var sc) ? StudentMarksViewModel.CalculateGrade(sc) : ""
        }).ToList();

        var recordedScores = existingMarks.Select(m => m.Score).ToList();
        var average = recordedScores.Count > 0 ? Math.Round(recordedScores.Average(), 3) : 0;
        var overallGrade = recordedScores.Count > 0 ? StudentMarksViewModel.CalculateGrade(average) : "-";

        return Json(new
        {
            studentName = student?.User.FullName ?? string.Empty,
            studentNumber = student?.StudentNumber ?? string.Empty,
            semesterName = student?.Semester.Name ?? term.Name,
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
        var removedCount = 0;
        var validScores = new List<decimal>();

        foreach (var item in model.Marks)
        {
            if (item.Score.HasValue)
            {
                var score = Math.Clamp(item.Score.Value, 0, 100);
                validScores.Add(score);

                // Find or create the semester assessment for this subject and term
                var assessment = await dbContext.Assessments.FirstOrDefaultAsync(a =>
                    a.SubjectId == item.SubjectId &&
                    a.AcademicTermId == model.AcademicTermId);

                if (assessment is null)
                {
                    assessment = new Assessment
                    {
                        Name = "Semester Final",
                        SubjectId = item.SubjectId,
                        AcademicTermId = model.AcademicTermId,
                        MaxScore = 100,
                        AssessmentDate = DateOnly.FromDateTime(DateTime.UtcNow),
                        IsPublished = model.IsPublished,
                        Status = model.IsPublished ? "Published" : "Draft"
                    };
                    dbContext.Assessments.Add(assessment);
                    await dbContext.SaveChangesAsync();
                }
                else if (model.IsPublished && !assessment.IsPublished)
                {
                    // Publishing marks for this unit also makes the assessment visible.
                    assessment.IsPublished = true;
                    assessment.Status = "Published";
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
                        EnteredAtUtc = DateTime.UtcNow,
                        IsPublished = model.IsPublished
                    };
                    dbContext.Marks.Add(mark);
                }
                else
                {
                    mark.Score = score;
                    mark.EnteredByUserId = adminUserId;
                    mark.EnteredAtUtc = DateTime.UtcNow;
                    mark.IsPublished = model.IsPublished;
                }

                savedCount++;
            }
            else
            {
                // An empty score means "remove this mark" so mistakes can be corrected.
                var existingMark = await dbContext.Marks
                    .FirstOrDefaultAsync(m =>
                        m.StudentId == student.Id &&
                        m.Assessment.SubjectId == item.SubjectId &&
                        m.Assessment.AcademicTermId == model.AcademicTermId);

                if (existingMark is not null)
                {
                    dbContext.Marks.Remove(existingMark);
                    removedCount++;
                }
            }
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        await auditLogService.LogAsync(
            "SaveMarks",
            User.Identity?.Name ?? "Admin",
            $"Saved {savedCount} marks and removed {removedCount} marks for student {student.StudentNumber} ({student.User.FullName}) in term {term.Name}. Status: {(model.IsPublished ? "Published" : "Draft")}",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        if (validScores.Count > 0)
        {
            var avg = Math.Round(validScores.Average(), 3);
            var overallGrade = StudentMarksViewModel.CalculateGrade(avg);
            return SetMessageAndReturn($"Semester marks saved for {student.User.FullName} ({term.Name})! Units: {savedCount}, removed: {removedCount}, Average: {avg}, Overall Grade: {overallGrade}", "success");
        }

        return SetMessageAndReturn($"Marks saved for {student.User.FullName}. Removed: {removedCount}.", "success");
    }

    // Toggle single assessment publication
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePublishAssessment(int assessmentId)
    {
        var assessment = await dbContext.Assessments
            .Include(a => a.Marks)
            .FirstOrDefaultAsync(a => a.Id == assessmentId);

        if (assessment is null)
        {
            return SetMessageAndReturn("Assessment record not found.", "danger");
        }

        assessment.IsPublished = !assessment.IsPublished;
        assessment.Status = assessment.IsPublished ? "Published" : "Draft";

        foreach (var mark in assessment.Marks)
        {
            mark.IsPublished = assessment.IsPublished;
        }

        await dbContext.SaveChangesAsync();

        await auditLogService.LogAsync(
            assessment.IsPublished ? "PublishAssessment" : "UnpublishAssessment",
            User.Identity?.Name ?? "Admin",
            $"Changed publication of assessment {assessment.Name} (ID: {assessment.Id}) to {assessment.Status}.",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        return SetMessageAndReturn($"Assessment '{assessment.Name}' status updated to {assessment.Status}.", "success");
    }

    // Toggle single mark publication
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleMarkPublication(int markId)
    {
        var mark = await dbContext.Marks
            .Include(m => m.Student).ThenInclude(s => s.User)
            .Include(m => m.Assessment)
            .FirstOrDefaultAsync(m => m.Id == markId);

        if (mark is null)
        {
            return SetMessageAndReturn("Mark record not found.", "danger");
        }

        mark.IsPublished = !mark.IsPublished;
        await dbContext.SaveChangesAsync();

        await auditLogService.LogAsync(
            "ToggleMarkPublication",
            User.Identity?.Name ?? "Admin",
            $"Mark ID {mark.Id} for student {mark.Student.StudentNumber} set to {(mark.IsPublished ? "Published" : "Draft")}",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        return SetMessageAndReturn($"Mark visibility set to {(mark.IsPublished ? "Published" : "Draft (Hidden from student)")}.", "success");
    }

    // Publish or Unpublish All Marks in a Semester
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublishSemesterResults(int termId, bool publish)
    {
        var term = await dbContext.AcademicTerms.FirstOrDefaultAsync(t => t.Id == termId);
        if (term is null)
        {
            return SetMessageAndReturn("Academic semester not found.", "danger");
        }

        var assessments = await dbContext.Assessments
            .Where(a => a.AcademicTermId == termId)
            .Include(a => a.Marks)
            .ToListAsync();

        foreach (var a in assessments)
        {
            a.IsPublished = publish;
            a.Status = publish ? "Published" : "Draft";
            foreach (var m in a.Marks)
            {
                m.IsPublished = publish;
            }
        }

        await dbContext.SaveChangesAsync();

        await auditLogService.LogAsync(
            publish ? "PublishSemesterResults" : "UnpublishSemesterResults",
            User.Identity?.Name ?? "Admin",
            $"{(publish ? "Published" : "Unpublished")} all results for semester '{term.Name}' ({assessments.Count} assessments affected).",
            HttpContext.Connection.RemoteIpAddress?.ToString());

        return SetMessageAndReturn($"Results for semester '{term.Name}' have been {(publish ? "PUBLISHED (Visible to students)" : "UNPUBLISHED (Hidden from students)")}.", "success");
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

        var subject = new Subject
        {
            Code = code,
            Name = model.Name.Trim(),
            CreditHours = model.CreditHours > 0 ? model.CreditHours : 3
        };

        dbContext.Subjects.Add(subject);
        await dbContext.SaveChangesAsync();

        await auditLogService.LogAsync("AddSubject", User.Identity?.Name ?? "Admin", $"Added subject: {subject.Code} - {subject.Name} ({subject.CreditHours} credits)");
        return SetMessageAndReturn($"Subject '{model.Name.Trim()}' ({code}) added successfully with {subject.CreditHours} credit hours.", "success");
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

        await auditLogService.LogAsync("DeleteSubject", User.Identity?.Name ?? "Admin", $"Deleted subject: {subject.Code} - {subject.Name}");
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

        await auditLogService.LogAsync("AddTerm", User.Identity?.Name ?? "Admin", $"Added academic semester: {name}");
        return SetMessageAndReturn($"Academic term '{name}' added successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAssessment(AddAssessmentViewModel model)
    {
        if (!ModelState.IsValid || model.MaxScore <= 0 ||
            model.AssessmentDate == default ||
            !await dbContext.Subjects.AnyAsync(item => item.Id == model.SubjectId) ||
            !await dbContext.AcademicTerms.AnyAsync(item => item.Id == model.AcademicTermId))
        {
            return SetMessageAndReturn("Please check assessment details, subject, and semester selections.", "danger");
        }

        if (await dbContext.Assessments.AnyAsync(item =>
                item.SubjectId == model.SubjectId && item.AcademicTermId == model.AcademicTermId))
        {
            return SetMessageAndReturn("An assessment for this unit and semester already exists.", "warning");
        }

        var assessment = new Assessment
        {
            Name = model.Name.Trim(),
            SubjectId = model.SubjectId,
            AcademicTermId = model.AcademicTermId,
            MaxScore = model.MaxScore,
            AssessmentDate = model.AssessmentDate,
            IsPublished = model.IsPublished,
            Status = model.IsPublished ? "Published" : "Draft"
        };

        dbContext.Assessments.Add(assessment);
        await dbContext.SaveChangesAsync();

        await auditLogService.LogAsync("AddAssessment", User.Identity?.Name ?? "Admin", $"Created assessment: {assessment.Name} (Status: {assessment.Status})");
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

        if (model.SemesterId <= 0 || !await dbContext.AcademicTerms.AnyAsync(item => item.Id == model.SemesterId))
        {
            return SetMessageAndReturn("Please select a valid semester from the dropdown.", "warning");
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

        var student = new Student
        {
            UserId = studentUser.Id,
            StudentNumber = studentNumber,
            SemesterId = model.SemesterId,
            FacultyName = string.IsNullOrWhiteSpace(model.FacultyName) ? "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY" : model.FacultyName.Trim(),
            DepartmentName = string.IsNullOrWhiteSpace(model.DepartmentName) ? "IT" : model.DepartmentName.Trim(),
            IntakeYear = string.IsNullOrWhiteSpace(model.IntakeYear) ? "2024" : model.IntakeYear.Trim(),
            AcademicLevel = string.IsNullOrWhiteSpace(model.AcademicLevel) ? "Undergraduate" : model.AcademicLevel.Trim()
        };

        dbContext.Students.Add(student);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        await auditLogService.LogAsync("AddStudent", User.Identity?.Name ?? "Admin", $"Registered student: {student.StudentNumber} - {studentUser.FullName} (Semester ID: {model.SemesterId})");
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

        await auditLogService.LogAsync("DeleteStudent", User.Identity?.Name ?? "Admin", $"Deleted student record ID: {studentId} ({student.StudentNumber})");
        return SetMessageAndReturn("Student record and user account removed successfully.", "success");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetStudentPassword(ResetStudentPasswordViewModel model)
    {
        if (!ModelState.IsValid || model.StudentId <= 0 || string.IsNullOrWhiteSpace(model.NewPassword))
        {
            return SetMessageAndReturn("Password must be at least 8 characters and include upper case, lower case, a number and a symbol.", "danger");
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

        await auditLogService.LogAsync("ResetPassword", User.Identity?.Name ?? "Admin", $"Reset password for student: {student.StudentNumber} ({user.UserName})");
        return SetMessageAndReturn($"Password updated successfully for {user.UserName}.", "success");
    }

    // ==============================================================
    // EDIT STUDENT PROFILE (fix registration mistakes)
    // ==============================================================
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStudent(EditStudentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return SetMessageAndReturn("Please provide valid student details.", "danger");
        }

        var student = await dbContext.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == model.StudentId);

        if (student is null)
        {
            return SetMessageAndReturn("Student record not found.", "danger");
        }

        if (!await dbContext.AcademicTerms.AnyAsync(t => t.Id == model.SemesterId))
        {
            return SetMessageAndReturn("Please select a valid semester.", "warning");
        }

        var userName = model.UserName.Trim();
        var studentNumber = model.StudentNumber.Trim();

        var existingUser = await userManager.FindByNameAsync(userName);
        if (existingUser is not null && existingUser.Id != student.UserId)
        {
            return SetMessageAndReturn($"Username '{userName}' is already taken. Please choose another username.", "warning");
        }

        if (await dbContext.Students.AnyAsync(s => s.StudentNumber == studentNumber && s.Id != student.Id))
        {
            return SetMessageAndReturn($"Student ID '{studentNumber}' is already used by another student.", "warning");
        }

        var user = await userManager.FindByIdAsync(student.UserId);
        if (user is null)
        {
            return SetMessageAndReturn("Linked user account not found.", "danger");
        }

        if (!string.Equals(user.UserName, userName, StringComparison.OrdinalIgnoreCase))
        {
            var setUserName = await userManager.SetUserNameAsync(user, userName);
            if (!setUserName.Succeeded)
            {
                var err = string.Join(", ", setUserName.Errors.Select(e => e.Description));
                return SetMessageAndReturn($"Could not update username: {err}", "danger");
            }
        }

        user.FullName = model.FullName.Trim();
        var userUpdate = await userManager.UpdateAsync(user);
        if (!userUpdate.Succeeded)
        {
            var err = string.Join(", ", userUpdate.Errors.Select(e => e.Description));
            return SetMessageAndReturn($"Could not update student account: {err}", "danger");
        }

        student.StudentNumber = studentNumber;
        student.SemesterId = model.SemesterId;
        student.FacultyName = string.IsNullOrWhiteSpace(model.FacultyName) ? "BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY" : model.FacultyName.Trim();
        student.DepartmentName = string.IsNullOrWhiteSpace(model.DepartmentName) ? "IT" : model.DepartmentName.Trim();
        student.IntakeYear = string.IsNullOrWhiteSpace(model.IntakeYear) ? "2024" : model.IntakeYear.Trim();
        student.AcademicLevel = string.IsNullOrWhiteSpace(model.AcademicLevel) ? "Undergraduate" : model.AcademicLevel.Trim();

        await dbContext.SaveChangesAsync();

        await auditLogService.LogAsync(
            "EditStudent",
            User.Identity?.Name ?? "Admin",
            $"Updated student profile: {student.StudentNumber} - {user.FullName} (Semester ID: {student.SemesterId})");

        return SetMessageAndReturn($"Student '{user.FullName}' updated successfully.", "success");
    }

    // ==============================================================
    // DATA COMPLETENESS / MISSING MARKS REPORT
    // ==============================================================
    [HttpGet]
    public async Task<IActionResult> MissingMarks(int? termId = null)
    {
        var terms = await dbContext.AcademicTerms
            .AsNoTracking()
            .OrderBy(item => item.StartsOn)
            .ToListAsync();

        var selectedTerm = termId is null
            ? terms.FirstOrDefault()
            : terms.FirstOrDefault(t => t.Id == termId);

        var viewModel = new MissingMarksViewModel
        {
            SelectedTermId = selectedTerm?.Id,
            SelectedTermName = selectedTerm?.Name ?? "No semester selected",
            Terms = terms
                .Select(item => new SelectListItem(item.Name, item.Id.ToString(), item.Id == selectedTerm?.Id))
                .ToList()
        };

        if (selectedTerm is null)
        {
            return View(viewModel);
        }

        // All curriculum units are considered for the selected semester.
        var subjects = await dbContext.Subjects
            .AsNoTracking()
            .OrderBy(s => s.Code)
            .ToListAsync();

        // Only students enrolled in this semester are expected to have marks here.
        var students = await dbContext.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.Semester)
            .Where(s => s.SemesterId == selectedTerm.Id)
            .OrderBy(s => s.StudentNumber)
            .ToListAsync();

        var recorded = await dbContext.Marks
            .AsNoTracking()
            .Where(m => m.Assessment.AcademicTermId == selectedTerm.Id)
            .Select(m => new { m.StudentId, m.Assessment.SubjectId })
            .ToListAsync();

        var completedByStudent = recorded
            .GroupBy(m => m.StudentId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.SubjectId).ToHashSet());

        viewModel.TotalSubjects = subjects.Count;
        viewModel.Rows = students.Select(student =>
        {
            var completed = completedByStudent.TryGetValue(student.Id, out var set)
                ? set
                : new HashSet<int>();

            return new MissingMarksRow
            {
                StudentId = student.Id,
                StudentNumber = student.StudentNumber,
                StudentName = student.User.FullName,
                SemesterName = student.Semester.Name,
                CompletedUnits = subjects.Count(s => completed.Contains(s.Id)),
                TotalUnits = subjects.Count,
                MissingUnits = subjects
                    .Where(s => !completed.Contains(s.Id))
                    .Select(s => $"{s.Code} — {s.Name}")
                    .ToList()
            };
        }).ToList();

        return View(viewModel);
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
            .Include(item => item.Student)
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

        var oldScore = mark.Score;
        mark.Score = model.Score;
        mark.IsPublished = model.IsPublished;
        mark.EnteredByUserId = adminUserId;
        mark.EnteredAtUtc = DateTime.UtcNow;

        // Keep the assessment visibility in sync so a published mark is actually visible.
        if (model.IsPublished)
        {
            mark.Assessment.IsPublished = true;
            mark.Assessment.Status = "Published";
        }

        await dbContext.SaveChangesAsync();

        await auditLogService.LogAsync(
            "UpdateMark",
            User.Identity?.Name ?? "Admin",
            $"Updated mark ID: {mark.Id} for student {mark.Student.StudentNumber} from {oldScore} to {mark.Score}. Published: {mark.IsPublished}");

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

        await auditLogService.LogAsync("DeleteMark", User.Identity?.Name ?? "Admin", $"Deleted mark ID: {markId}");
        return SetMessageAndReturn("Mark deleted successfully.", "success");
    }

    private IActionResult SetMessageAndReturn(string message, string type = "info")
    {
        TempData["AdminMessage"] = message;
        TempData["AdminMessageType"] = type;
        return RedirectToAction(nameof(Index));
    }
}
