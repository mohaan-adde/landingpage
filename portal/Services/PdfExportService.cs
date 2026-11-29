using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using portal.Models;

namespace portal.Services;

public interface IPdfExportService
{
    byte[] GenerateSemesterResultPdf(StudentMarksViewModel model, string? logoPhysicalPath);
}

public class PdfExportService : IPdfExportService
{
    static PdfExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateSemesterResultPdf(StudentMarksViewModel model, string? logoPhysicalPath)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(9.5f).FontColor("#1e293b"));

                // Header
                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        if (!string.IsNullOrEmpty(logoPhysicalPath) && File.Exists(logoPhysicalPath))
                        {
                            row.ConstantItem(60).Height(60).Image(logoPhysicalPath);
                        }

                        row.RelativeItem().PaddingLeft(12).Column(head =>
                        {
                            head.Item().Text("GLOBAL SCIENCE UNIVERSITY (GSU)")
                                .FontSize(15)
                                .Bold()
                                .FontColor("#1e3a8a");
                            head.Item().Text("FACULTY OF COMPUTER SCIENCES & INFORMATION TECHNOLOGY")
                                .FontSize(10)
                                .SemiBold()
                                .FontColor("#475569");
                            head.Item().Text("OFFICIAL STUDENT SEMESTER EXAMINATION RESULT REPORT")
                                .FontSize(9)
                                .Bold()
                                .FontColor("#b45309");
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(2).LineColor("#1e3a8a");
                    col.Item().PaddingTop(1).LineHorizontal(1).LineColor("#d97706");
                });

                // Content
                page.Content().PaddingTop(12).Column(col =>
                {
                    // Student Details Box
                    col.Item().Background("#f8fafc").Border(1).BorderColor("#cbd5e1").Padding(10).Column(details =>
                    {
                        details.Item().Row(r =>
                        {
                            r.RelativeItem().Column(c =>
                            {
                                c.Item().Text(t =>
                                {
                                    t.Span("Full Name: ").SemiBold().FontColor("#475569");
                                    t.Span(model.StudentName).Bold().FontColor("#0f172a");
                                });
                                c.Item().PaddingTop(3).Text(t =>
                                {
                                    t.Span("Reg. No / Student ID: ").SemiBold().FontColor("#475569");
                                    t.Span(model.StudentNumber).Bold().FontColor("#0f172a");
                                });
                                c.Item().PaddingTop(3).Text(t =>
                                {
                                    t.Span("Intake Year: ").SemiBold().FontColor("#475569");
                                    t.Span(model.IntakeYear).FontColor("#0f172a");
                                });
                            });

                            r.RelativeItem().Column(c =>
                            {
                                c.Item().Text(t =>
                                {
                                    t.Span("Department: ").SemiBold().FontColor("#475569");
                                    t.Span(model.DepartmentName).Bold().FontColor("#0f172a");
                                });
                                c.Item().PaddingTop(3).Text(t =>
                                {
                                    t.Span("Faculty: ").SemiBold().FontColor("#475569");
                                    t.Span(model.FacultyName).FontColor("#0f172a");
                                });
                                c.Item().PaddingTop(3).Text(t =>
                                {
                                    t.Span("Semester: ").SemiBold().FontColor("#475569");
                                    t.Span(model.SelectedTermName).Bold().FontColor("#1e3a8a");
                                });
                            });
                        });
                    });

                    // Space
                    col.Item().Height(12);

                    // Results Table
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(30);  // #
                            columns.ConstantColumn(75);  // Code
                            columns.RelativeColumn(3);   // Unit Name
                            columns.ConstantColumn(50);  // Credit
                            columns.ConstantColumn(55);  // Marks
                            columns.ConstantColumn(45);  // Grade
                            columns.ConstantColumn(55);  // Status
                        });

                        // Header row
                        table.Header(header =>
                        {
                            header.Cell().Background("#1e3a8a").Padding(6).AlignCenter().Text("#").Bold().FontColor(Colors.White);
                            header.Cell().Background("#1e3a8a").Padding(6).Text("Code").Bold().FontColor(Colors.White);
                            header.Cell().Background("#1e3a8a").Padding(6).Text("Unit / Subject Name").Bold().FontColor(Colors.White);
                            header.Cell().Background("#1e3a8a").Padding(6).AlignCenter().Text("Credit").Bold().FontColor(Colors.White);
                            header.Cell().Background("#1e3a8a").Padding(6).AlignCenter().Text("Marks").Bold().FontColor(Colors.White);
                            header.Cell().Background("#1e3a8a").Padding(6).AlignCenter().Text("Grade").Bold().FontColor(Colors.White);
                            header.Cell().Background("#1e3a8a").Padding(6).AlignCenter().Text("Status").Bold().FontColor(Colors.White);
                        });

                        // Data rows
                        var idx = 1;
                        foreach (var mark in model.Marks)
                        {
                            var bg = idx % 2 == 0 ? "#f8fafc" : "#ffffff";
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e2e8f0").Padding(5).AlignCenter().Text(idx.ToString()).FontColor("#64748b");
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e2e8f0").Padding(5).Text(mark.CourseCode).SemiBold().FontColor("#1e293b");
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e2e8f0").Padding(5).Text(mark.Subject).FontColor("#0f172a");
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e2e8f0").Padding(5).AlignCenter().Text(mark.CreditHours.ToString());
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e2e8f0").Padding(5).AlignCenter().Text(mark.Score.ToString("0.##")).Bold().FontColor("#0f172a");
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e2e8f0").Padding(5).AlignCenter().Text(mark.Grade).Bold().FontColor(mark.Grade.StartsWith("A") ? "#16a34a" : mark.Grade.StartsWith("B") ? "#2563eb" : "#ca8a04");
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e2e8f0").Padding(5).AlignCenter().Text(mark.Status).Bold().FontColor(mark.Status == "Pass" ? "#16a34a" : "#dc2626");
                            idx++;
                        }
                    });

                    // Summary Section
                    col.Item().PaddingTop(12).Row(r =>
                    {
                        r.RelativeItem(2).PaddingRight(15).Column(left =>
                        {
                            left.Item().Text("Grading System:").SemiBold().FontColor("#475569").FontSize(8.5f);
                            left.Item().Text("A+ (90-100) = 4.0 | A (85-89) = 4.0 | B+ (80-84) = 3.5 | B (75-79) = 3.0").FontSize(8).FontColor("#64748b");
                            left.Item().Text("C+ (70-74) = 2.5 | C (65-69) = 2.0 | D+ (60-64) = 1.5 | D (50-59) = 1.0 | F (<50) = 0.0").FontSize(8).FontColor("#64748b");
                            left.Item().PaddingTop(15).Row(signatures =>
                            {
                                signatures.RelativeItem().Column(sig =>
                                {
                                    sig.Item().LineHorizontal(1).LineColor("#94a3b8");
                                    sig.Item().PaddingTop(3).Text("Dean of Faculty").FontSize(8.5f).SemiBold().AlignCenter();
                                });
                                signatures.ConstantItem(20);
                                signatures.RelativeItem().Column(sig =>
                                {
                                    sig.Item().LineHorizontal(1).LineColor("#94a3b8");
                                    sig.Item().PaddingTop(3).Text("Academic Registrar").FontSize(8.5f).SemiBold().AlignCenter();
                                });
                            });
                        });

                        r.RelativeItem(1.5f).Background("#f1f5f9").Border(1).BorderColor("#cbd5e1").Padding(10).Column(summary =>
                        {
                            summary.Item().Row(s =>
                            {
                                s.RelativeItem().Text("Total Average:").SemiBold().FontColor("#475569");
                                s.ConstantItem(70).AlignRight().Text($"{model.TotalAverageMarks:0.###}").Bold().FontColor("#0f172a");
                            });
                            summary.Item().PaddingTop(3).Row(s =>
                            {
                                s.RelativeItem().Text("Done Units:").SemiBold().FontColor("#475569");
                                s.ConstantItem(70).AlignRight().Text($"{model.DoneUnits}").Bold().FontColor("#0f172a");
                            });
                            summary.Item().PaddingTop(3).Row(s =>
                            {
                                s.RelativeItem().Text("Total Credits:").SemiBold().FontColor("#475569");
                                s.ConstantItem(70).AlignRight().Text($"{model.TotalCreditHours}").Bold().FontColor("#0f172a");
                            });
                            summary.Item().PaddingTop(3).Row(s =>
                            {
                                s.RelativeItem().Text("Semester GPA:").SemiBold().FontColor("#475569");
                                s.ConstantItem(70).AlignRight().Text($"{model.SemesterGpa:0.00}").Bold().FontColor("#1e3a8a");
                            });
                            summary.Item().PaddingTop(3).Row(s =>
                            {
                                s.RelativeItem().Text("Overall Grade:").SemiBold().FontColor("#475569");
                                s.ConstantItem(70).AlignRight().Text(model.OverallGrade).Bold().FontSize(12).FontColor(model.OverallGrade.StartsWith("A") ? "#16a34a" : "#2563eb");
                            });
                        });
                    });
                });

                // Footer
                page.Footer().Column(col =>
                {
                    col.Item().LineHorizontal(1).LineColor("#e2e8f0");
                    col.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text(t =>
                        {
                            t.Span("Global Student Portal — Global Science University • Generated on: ").FontSize(8).FontColor("#64748b");
                            t.Span(DateTime.Now.ToString("dd MMM yyyy, HH:mm")).FontSize(8).SemiBold().FontColor("#334155");
                        });
                        row.ConstantItem(80).AlignRight().Text(t =>
                        {
                            t.Span("Page ").FontSize(8).FontColor("#64748b");
                            t.CurrentPageNumber().FontSize(8).Bold().FontColor("#334155");
                            t.Span(" of ").FontSize(8).FontColor("#64748b");
                            t.TotalPages().FontSize(8).Bold().FontColor("#334155");
                        });
                    });
                });
            });
        });

        return doc.GeneratePdf();
    }
}
