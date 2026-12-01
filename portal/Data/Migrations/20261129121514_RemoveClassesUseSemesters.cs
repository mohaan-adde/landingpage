using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace portal.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveClassesUseSemesters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assessments_Classes_SchoolClassId",
                table: "Assessments");

            migrationBuilder.DropForeignKey(
                name: "FK_Students_Classes_ClassId",
                table: "Students");

            // Make sure a semester exists before mapping legacy students to one.
            migrationBuilder.Sql(
                """
                INSERT INTO "AcademicTerms" ("Name", "StartsOn", "EndsOn")
                SELECT 'SEMESTER 1', CURRENT_DATE, CURRENT_DATE + 120
                WHERE NOT EXISTS (SELECT 1 FROM "AcademicTerms");
                """);

            // Map legacy classes (Year One/Two/...) to their matching semester.
            migrationBuilder.Sql(
                """
                UPDATE "Students" s
                SET "ClassId" = t."Id"
                FROM "Classes" c, "AcademicTerms" t
                WHERE s."ClassId" = c."Id"
                  AND (
                      (c."Name" ILIKE '%one%'   AND t."Name" = 'YEAR ONE:SEM1') OR
                      (c."Name" ILIKE '%two%'   AND t."Name" = 'YEAR TWO:SEM1') OR
                      (c."Name" ILIKE '%three%' AND t."Name" = 'YEAR THREE:SEM1') OR
                      (c."Name" ILIKE '%four%'  AND t."Name" = 'YEAR FOUR:SEM1') OR
                      (c."Name" ILIKE '%five%'  AND t."Name" = 'YEAR FIVE:SEM1')
                  );
                """);

            // Any remaining legacy values fall back to the earliest semester.
            migrationBuilder.Sql(
                """
                UPDATE "Students"
                SET "ClassId" = (SELECT MIN("Id") FROM "AcademicTerms")
                WHERE "ClassId" NOT IN (SELECT "Id" FROM "AcademicTerms");
                """);

            migrationBuilder.DropTable(
                name: "Classes");

            migrationBuilder.DropIndex(
                name: "IX_Assessments_SchoolClassId",
                table: "Assessments");

            migrationBuilder.DropIndex(
                name: "IX_Assessments_SubjectId",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "SchoolClassId",
                table: "Assessments");

            migrationBuilder.RenameColumn(
                name: "ClassId",
                table: "Students",
                newName: "SemesterId");

            migrationBuilder.RenameIndex(
                name: "IX_Students_ClassId",
                table: "Students",
                newName: "IX_Students_SemesterId");

            // Merge duplicate assessments (same subject + semester) before the unique index.
            // 1. Drop marks that would collide after merging (same student, same subject + semester).
            migrationBuilder.Sql(
                """
                DELETE FROM "Marks" m
                USING (
                    SELECT m2."Id"
                    FROM "Marks" m2
                    JOIN "Assessments" a2 ON a2."Id" = m2."AssessmentId"
                    JOIN (
                        SELECT "SubjectId", "AcademicTermId", MIN("Id") AS keep_id
                        FROM "Assessments"
                        GROUP BY "SubjectId", "AcademicTermId"
                        HAVING COUNT(*) > 1
                    ) d ON d."SubjectId" = a2."SubjectId" AND d."AcademicTermId" = a2."AcademicTermId"
                    WHERE a2."Id" <> d.keep_id
                      AND EXISTS (
                          SELECT 1
                          FROM "Marks" m3
                          JOIN "Assessments" a3 ON a3."Id" = m3."AssessmentId"
                          WHERE m3."StudentId" = m2."StudentId"
                            AND a3."SubjectId" = a2."SubjectId"
                            AND a3."AcademicTermId" = a2."AcademicTermId"
                            AND m3."Id" <> m2."Id"
                      )
                ) dup
                WHERE dup."Id" = m."Id";
                """);

            // 2. Re-point remaining marks to the kept assessment.
            migrationBuilder.Sql(
                """
                UPDATE "Marks" m
                SET "AssessmentId" = d.keep_id
                FROM "Assessments" a
                JOIN (
                    SELECT "SubjectId", "AcademicTermId", MIN("Id") AS keep_id
                    FROM "Assessments"
                    GROUP BY "SubjectId", "AcademicTermId"
                ) d ON d."SubjectId" = a."SubjectId" AND d."AcademicTermId" = a."AcademicTermId"
                WHERE m."AssessmentId" = a."Id" AND a."Id" <> d.keep_id;
                """);

            // 3. Remove the duplicate assessments.
            migrationBuilder.Sql(
                """
                DELETE FROM "Assessments" a
                USING (
                    SELECT "SubjectId", "AcademicTermId", MIN("Id") AS keep_id
                    FROM "Assessments"
                    GROUP BY "SubjectId", "AcademicTermId"
                    HAVING COUNT(*) > 1
                ) d
                WHERE a."SubjectId" = d."SubjectId"
                  AND a."AcademicTermId" = d."AcademicTermId"
                  AND a."Id" <> d.keep_id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_SubjectId_AcademicTermId",
                table: "Assessments",
                columns: new[] { "SubjectId", "AcademicTermId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Students_AcademicTerms_SemesterId",
                table: "Students",
                column: "SemesterId",
                principalTable: "AcademicTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Students_AcademicTerms_SemesterId",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Assessments_SubjectId_AcademicTermId",
                table: "Assessments");

            migrationBuilder.RenameColumn(
                name: "SemesterId",
                table: "Students",
                newName: "ClassId");

            migrationBuilder.RenameIndex(
                name: "IX_Students_SemesterId",
                table: "Students",
                newName: "IX_Students_ClassId");

            migrationBuilder.AddColumn<int>(
                name: "SchoolClassId",
                table: "Assessments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Classes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Classes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_SchoolClassId",
                table: "Assessments",
                column: "SchoolClassId");

            migrationBuilder.CreateIndex(
                name: "IX_Assessments_SubjectId",
                table: "Assessments",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Classes_Name",
                table: "Classes",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Assessments_Classes_SchoolClassId",
                table: "Assessments",
                column: "SchoolClassId",
                principalTable: "Classes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Students_Classes_ClassId",
                table: "Students",
                column: "ClassId",
                principalTable: "Classes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
