using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using portal.Models;

namespace portal.Data;

public class PortalDbContext(DbContextOptions<PortalDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<AcademicTerm> AcademicTerms => Set<AcademicTerm>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<Mark> Marks => Set<Mark>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Student>()
            .HasIndex(student => student.StudentNumber)
            .IsUnique();
        builder.Entity<Student>()
            .HasIndex(student => student.UserId)
            .IsUnique();
        builder.Entity<Student>()
            .HasOne(student => student.User)
            .WithOne()
            .HasForeignKey<Student>(student => student.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Student>()
            .HasOne(student => student.Class)
            .WithMany(schoolClass => schoolClass.Students)
            .HasForeignKey(student => student.ClassId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<SchoolClass>()
            .HasIndex(schoolClass => schoolClass.Name)
            .IsUnique();
        builder.Entity<Subject>()
            .HasIndex(subject => subject.Code)
            .IsUnique();
        builder.Entity<AcademicTerm>()
            .HasIndex(term => term.Name)
            .IsUnique();

        builder.Entity<Assessment>()
            .Property(assessment => assessment.MaxScore)
            .HasPrecision(7, 2);
        builder.Entity<Assessment>()
            .HasOne(assessment => assessment.SchoolClass)
            .WithMany(schoolClass => schoolClass.Assessments)
            .HasForeignKey(assessment => assessment.SchoolClassId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Assessment>()
            .HasOne(assessment => assessment.Subject)
            .WithMany(subject => subject.Assessments)
            .HasForeignKey(assessment => assessment.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Assessment>()
            .HasOne(assessment => assessment.AcademicTerm)
            .WithMany(term => term.Assessments)
            .HasForeignKey(assessment => assessment.AcademicTermId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Mark>()
            .Property(mark => mark.Score)
            .HasPrecision(7, 2);
        builder.Entity<Mark>()
            .HasIndex(mark => new { mark.AssessmentId, mark.StudentId })
            .IsUnique();
        builder.Entity<Mark>()
            .HasOne(mark => mark.Student)
            .WithMany(student => student.Marks)
            .HasForeignKey(mark => mark.StudentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Mark>()
            .HasOne(mark => mark.Assessment)
            .WithMany(assessment => assessment.Marks)
            .HasForeignKey(mark => mark.AssessmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Mark>()
            .HasOne(mark => mark.EnteredBy)
            .WithMany()
            .HasForeignKey(mark => mark.EnteredByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
