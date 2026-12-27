using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ToeicSpace.Content.Infrastructure.Persistence.Migrations;

public partial class AddCourseTeacher : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(name: "TeacherId", table: "Courses", type: "char(36)",
            nullable: true, collation: "ascii_general_ci");
        migrationBuilder.CreateIndex("IX_Courses_TeacherId_UpdatedAt_Id", "Courses",
            new[] { "TeacherId", "UpdatedAt", "Id" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_Courses_TeacherId_UpdatedAt_Id", "Courses");
        migrationBuilder.DropColumn("TeacherId", "Courses");
    }
}
