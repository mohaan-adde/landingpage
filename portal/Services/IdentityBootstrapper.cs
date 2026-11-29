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

            if (!await userManager.IsInRoleAsync(user, "Admin"))
            {
                var adminResult = await userManager.AddToRoleAsync(user, "Admin");
                EnsureSucceeded(adminResult, "assigning the Admin role");
            }
        }

        // Backward compatibility: Ensure existing marks and assessments are published by default
        await dbContext.Database.ExecuteSqlRawAsync(
            @"UPDATE ""Assessments"" SET ""IsPublished"" = TRUE, ""Status"" = 'Published' WHERE ""Status"" IS NULL OR ""Status"" = '';
              UPDATE ""Marks"" SET ""IsPublished"" = TRUE WHERE ""IsPublished"" IS FALSE;
              UPDATE ""Students"" SET ""FacultyName"" = 'BACHELOR OF SCIENCE IN INFORMATION TECHNOLOGY' WHERE ""FacultyName"" IS NULL OR ""FacultyName"" = '';
              UPDATE ""Students"" SET ""DepartmentName"" = 'IT' WHERE ""DepartmentName"" IS NULL OR ""DepartmentName"" = '';
              UPDATE ""Students"" SET ""IntakeYear"" = '2024' WHERE ""IntakeYear"" IS NULL OR ""IntakeYear"" = '';
              UPDATE ""Students"" SET ""AcademicLevel"" = 'Year Three' WHERE ""AcademicLevel"" IS NULL OR ""AcademicLevel"" = '';
              UPDATE ""Subjects"" SET ""CreditHours"" = 3 WHERE ""CreditHours"" = 0;");

        // 3. Remove Grade 10 to 12 / High School Classes
        var oldGradeClasses = await dbContext.Classes
            .Where(c => c.Name.StartsWith("Grade") || c.Name.Contains("10") || c.Name.Contains("11") || c.Name.Contains("12"))
            .Where(c => !c.Name.Contains("Year"))
            .ToListAsync();

        if (oldGradeClasses.Count != 0)
        {
            dbContext.Classes.RemoveRange(oldGradeClasses);
            await dbContext.SaveChangesAsync();
        }

        // 4. Remove old generic high school subjects if any
        var oldGenericSubjects = await dbContext.Subjects
            .Where(s => s.Code == "MATH101" || s.Code == "ENG101" || s.Code == "PHY101" || s.Code == "CHEM101" || s.Code == "BIO101")
            .ToListAsync();

        if (oldGenericSubjects.Count != 0)
        {
            dbContext.Subjects.RemoveRange(oldGenericSubjects);
            await dbContext.SaveChangesAsync();
        }

        // 5. Ensure Global Sciences University (GSU) Classes
        var targetClasses = new[] { "Year Four - IT", "Year Three - IT", "Year Two - IT", "Year One - IT" };
        foreach (var className in targetClasses)
        {
            if (!await dbContext.Classes.AnyAsync(c => c.Name == className))
            {
                dbContext.Classes.Add(new SchoolClass { Name = className });
            }
        }

        // 6. Ensure GSU IT Year Four 1st Semester Courses / Subjects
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

        // 7. Ensure Terms
        var terms = new[]
        {
            ("YEAR FOUR:SEM1", new DateOnly(2026, 9, 1), new DateOnly(2027, 2, 28)),
            ("YEAR THREE:SEM2", new DateOnly(2026, 2, 1), new DateOnly(2026, 6, 30)),
            ("Academic Year 2026-2027 (1st Semester)", new DateOnly(2026, 9, 1), new DateOnly(2027, 2, 28))
        };

        foreach (var (tName, starts, ends) in terms)
        {
            if (!await dbContext.AcademicTerms.AnyAsync(t => t.Name == tName))
            {
                dbContext.AcademicTerms.Add(new AcademicTerm
                {
                    Name = tName,
                    StartsOn = starts,
                    EndsOn = ends
                });
            }
        }

        await dbContext.SaveChangesAsync();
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
