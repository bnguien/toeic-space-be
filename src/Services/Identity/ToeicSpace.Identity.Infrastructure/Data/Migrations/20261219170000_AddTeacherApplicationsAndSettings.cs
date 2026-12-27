using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ToeicSpace.Identity.Infrastructure.Data.Migrations;

public partial class AddTeacherApplicationsAndSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex("IX_Users_Role_DeletedAt_FullName_Id", "Users",
            new[] { "Role", "DeletedAt", "FullName", "Id" });
        migrationBuilder.CreateTable("SystemSettings", table => new
        {
            Id = table.Column<int>(type: "int", nullable: false),
            AllowEmailRegistration = table.Column<bool>(type: "tinyint(1)", nullable: false),
            AllowTeacherApplications = table.Column<bool>(type: "tinyint(1)", nullable: false),
            TeacherInstructions = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4"),
            UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
            Version = table.Column<int>(type: "int", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_SystemSettings", x => x.Id))
            .Annotation("MySql:CharSet", "utf8mb4");
        migrationBuilder.InsertData("SystemSettings",
            new[] { "Id", "AllowEmailRegistration", "AllowTeacherApplications", "TeacherInstructions", "Version" },
            new object[] { 1, true, true, "", 0 });

        migrationBuilder.CreateTable("TeacherApplications", table => new
        {
            Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
            UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
            Statement = table.Column<string>(type: "varchar(1500)", maxLength: 1500, nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4"),
            SubmittedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
            Status = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4"),
            ReviewedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
            ReviewedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
            ReviewNote = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
        }, constraints: table => table.PrimaryKey("PK_TeacherApplications", x => x.Id))
            .Annotation("MySql:CharSet", "utf8mb4");
        migrationBuilder.CreateIndex("IX_TeacherApplications_Status_SubmittedAt_Id",
            "TeacherApplications", new[] { "Status", "SubmittedAt", "Id" });
        migrationBuilder.CreateIndex("IX_TeacherApplications_UserId_SubmittedAt",
            "TeacherApplications", new[] { "UserId", "SubmittedAt" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_Users_Role_DeletedAt_FullName_Id", "Users");
        migrationBuilder.DropTable("TeacherApplications");
        migrationBuilder.DropTable("SystemSettings");
    }
}
