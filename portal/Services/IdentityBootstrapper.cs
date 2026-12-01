using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using portal.Data;
using portal.Models;

namespace portal.Services;

public static class IdentityBootstrapper
{
    public static async Task SeedAdminAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PortalDbContext>();

        // Ensure roles exist
        foreach (var roleName in new[] { "Admin", "Student" })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
                EnsureSucceeded(roleResult, $"creating the {roleName} role");
            }
        }

        var userName = configuration["BootstrapAdmin:Username"] ?? configuration["BootstrapAdmin__Username"];
        var password = configuration["BootstrapAdmin:Password"] ?? configuration["BootstrapAdmin__Password"];

        if (!string.IsNullOrWhiteSpace(userName) && !string.IsNullOrWhiteSpace(password))
        {
            var user = await userManager.FindByNameAsync(userName);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = userName,
                    FullName = "System Administrator"
                };
                var userResult = await userManager.CreateAsync(user, password);
                EnsureSucceeded(userResult, "creating the bootstrap admin");
            }
            else
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                var resetResult = await userManager.ResetPasswordAsync(user, token, password);
                if (resetResult.Succeeded)
                {
                    await userManager.SetLockoutEndDateAsync(user, null);
                    await userManager.ResetAccessFailedCountAsync(user);
                }
            }

            if (!await userManager.IsInRoleAsync(user, "Admin"))
            {
                var adminResult = await userManager.AddToRoleAsync(user, "Admin");
                EnsureSucceeded(adminResult, "assigning the Admin role");
            }

            Console.WriteLine($"[BOOTSTRAP] Administrator account '{userName}' is ready.");
        }

        // Fill legacy defaults only. Never change publication state here:
        // drafts must stay hidden from students across restarts.
        await dbContext.Database.ExecuteSqlRawAsync(
            @"UPDATE ""Students"" SET ""FacultyName"" = 'BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY' WHERE ""FacultyName"" IS NULL OR ""FacultyName"" = '';
              UPDATE ""Students"" SET ""DepartmentName"" = 'IT' WHERE ""DepartmentName"" IS NULL OR ""DepartmentName"" = '';
              UPDATE ""Students"" SET ""IntakeYear"" = '2024' WHERE ""IntakeYear"" IS NULL OR ""IntakeYear"" = '';
              UPDATE ""Students"" SET ""AcademicLevel"" = 'Undergraduate' WHERE ""AcademicLevel"" IS NULL OR ""AcademicLevel"" = '';
              UPDATE ""Subjects"" SET ""CreditHours"" = 3 WHERE ""CreditHours"" = 0;");

        // Ensure Global Sciences University (GSU) IT subjects
        var gsuSubjects = new (string Code, string Name)[]
        {
            ("ISP401", "ISP Architecture Engineering"),
            ("SCCM401", "Microsoft System Center Configuration Manager (SCCM)"),
            ("ASP401", "C# & ASP.NET"),
            ("NET401", "Network Engineering"),
            ("SE401", "Software Engineering"),
            ("STAT302", "Probability and statics"),
            ("PSY302", "Intro .General Psychology"),
            ("FOC302", "Fiber Optic Communication"),
            ("JAVA302", "java with spring Boot"),
            ("DB302", "Oracle Database With React"),
            ("SEC302", "CompTIA Linux Security"),
            ("ENT302", "Entrepreneurship"),
            ("SOM302", "Somali Culture")
        };

        foreach (var sub in gsuSubjects)
        {
            if (!await dbContext.Subjects.AnyAsync(s => s.Code == sub.Code))
            {
                dbContext.Subjects.Add(new Subject { Code = sub.Code, Name = sub.Name });
            }
        }

        // Ensure the complete list of university semesters (matching the GSU system)
        var allGsuTerms = new (string Name, DateOnly Starts, DateOnly Ends)[]
        {
            ("YEAR ONE:SEM1", new DateOnly(2023, 9, 1), new DateOnly(2024, 1, 31)),
            ("YEAR ONE:SEM2", new DateOnly(2024, 2, 1), new DateOnly(2024, 6, 30)),
            ("YEAR TWO:SEM1", new DateOnly(2024, 9, 1), new DateOnly(2025, 1, 31)),
            ("YEAR TWO:SEM2", new DateOnly(2025, 2, 1), new DateOnly(2025, 6, 30)),
            ("YEAR THREE:SEM1", new DateOnly(2025, 9, 1), new DateOnly(2026, 1, 31)),
            ("YEAR THREE:SEM2", new DateOnly(2026, 2, 1), new DateOnly(2026, 6, 30)),
            ("YEAR FOUR:SEM1", new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 31)),
            ("YEAR FOUR:SEM2", new DateOnly(2027, 2, 1), new DateOnly(2027, 6, 30)),
            ("YEAR FIVE:SEM1", new DateOnly(2027, 9, 1), new DateOnly(2028, 1, 31)),
            ("YEAR FIVE:SEM2", new DateOnly(2028, 2, 1), new DateOnly(2028, 6, 30)),
            ("Internship", new DateOnly(2028, 7, 1), new DateOnly(2028, 10, 31))
        };

        foreach (var (tName, starts, ends) in allGsuTerms)
        {
            var existing = await dbContext.AcademicTerms.FirstOrDefaultAsync(t => t.Name == tName);
            if (existing is null)
            {
                dbContext.AcademicTerms.Add(new AcademicTerm
                {
                    Name = tName,
                    StartsOn = starts,
                    EndsOn = ends
                });
            }
            else
            {
                existing.StartsOn = starts;
                existing.EndsOn = ends;
            }
        }

        await dbContext.SaveChangesAsync();

        // Remove legacy "Academic Year ..." term if present (reassigning students & assessments to YEAR ONE:SEM1)
        var legacyTerms = await dbContext.AcademicTerms
            .Where(t => t.Name == "Academic Year 2026-2027 (1st Semester)" || t.Name.StartsWith("Academic Year "))
            .ToListAsync();

        if (legacyTerms.Count > 0)
        {
            var fallbackTerm = await dbContext.AcademicTerms.FirstOrDefaultAsync(t => t.Name == "YEAR ONE:SEM1");
            if (fallbackTerm is not null)
            {
                foreach (var legacyTerm in legacyTerms)
                {
                    await dbContext.Students
                        .Where(s => s.SemesterId == legacyTerm.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.SemesterId, fallbackTerm.Id));

                    var legacyAssessments = await dbContext.Assessments
                        .Where(a => a.AcademicTermId == legacyTerm.Id)
                        .ToListAsync();

                    foreach (var legacyAssessment in legacyAssessments)
                    {
                        var targetAssessment = await dbContext.Assessments
                            .FirstOrDefaultAsync(a => a.AcademicTermId == fallbackTerm.Id && a.SubjectId == legacyAssessment.SubjectId);

                        if (targetAssessment is null)
                        {
                            legacyAssessment.AcademicTermId = fallbackTerm.Id;
                        }
                        else
                        {
                            var legacyMarks = await dbContext.Marks
                                .Where(m => m.AssessmentId == legacyAssessment.Id)
                                .ToListAsync();

                            foreach (var mark in legacyMarks)
                            {
                                var existsInTarget = await dbContext.Marks
                                    .AnyAsync(m => m.AssessmentId == targetAssessment.Id && m.StudentId == mark.StudentId);

                                if (existsInTarget)
                                {
                                    dbContext.Marks.Remove(mark);
                                }
                                else
                                {
                                    mark.AssessmentId = targetAssessment.Id;
                                }
                            }

                            dbContext.Assessments.Remove(legacyAssessment);
                        }
                    }

                    await dbContext.SaveChangesAsync();
                    dbContext.AcademicTerms.Remove(legacyTerm);
                }

                await dbContext.SaveChangesAsync();
            }
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Identity failed while {operation}: {errors}");
        }
    }
}
