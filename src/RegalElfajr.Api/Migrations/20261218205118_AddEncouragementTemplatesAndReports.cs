using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace RegalElfajr.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEncouragementTemplatesAndReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSystemMessage",
                table: "Messages",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AllowEncouragement",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "EncouragementTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Category = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EncouragementTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GroupReports",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReporterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CairoDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolvedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroupReports_AspNetUsers_ReporterUserId",
                        column: x => x.ReporterUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GroupReports_AspNetUsers_ResolvedById",
                        column: x => x.ResolvedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GroupReports_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EncouragementLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateId = table.Column<int>(type: "int", nullable: false),
                    CairoDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EncouragementLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EncouragementLogs_AspNetUsers_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EncouragementLogs_AspNetUsers_SenderId",
                        column: x => x.SenderId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EncouragementLogs_EncouragementTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "EncouragementTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EncouragementLogs_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupInactiveEncourageLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CairoDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TemplateId = table.Column<int>(type: "int", nullable: false),
                    SentCount = table.Column<int>(type: "int", nullable: false),
                    TriggeredById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupInactiveEncourageLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroupInactiveEncourageLogs_AspNetUsers_TriggeredById",
                        column: x => x.TriggeredById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GroupInactiveEncourageLogs_EncouragementTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "EncouragementTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupInactiveEncourageLogs_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "EncouragementTemplates",
                columns: new[] { "Id", "Category", "IsActive", "SortOrder", "Text" },
                values: new object[,]
                {
                    { 1, "encourage", true, 1, "شِد حيلك يا بطل" },
                    { 2, "encourage", true, 2, "ربنا يثبّتك" },
                    { 3, "after_prayer", true, 3, "تقبّل الله" },
                    { 4, "inactive", true, 4, "إنت فين؟ مختفي ليه؟" },
                    { 5, "general", true, 5, "جزاك الله خيرًا" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_EncouragementLogs_GroupId",
                table: "EncouragementLogs",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_EncouragementLogs_RecipientId",
                table: "EncouragementLogs",
                column: "RecipientId");

            migrationBuilder.CreateIndex(
                name: "IX_EncouragementLogs_SenderId_CairoDate",
                table: "EncouragementLogs",
                columns: new[] { "SenderId", "CairoDate" });

            migrationBuilder.CreateIndex(
                name: "IX_EncouragementLogs_SenderId_RecipientId_CairoDate",
                table: "EncouragementLogs",
                columns: new[] { "SenderId", "RecipientId", "CairoDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EncouragementLogs_TemplateId",
                table: "EncouragementLogs",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupInactiveEncourageLogs_GroupId_CairoDate",
                table: "GroupInactiveEncourageLogs",
                columns: new[] { "GroupId", "CairoDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroupInactiveEncourageLogs_TemplateId",
                table: "GroupInactiveEncourageLogs",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_GroupInactiveEncourageLogs_TriggeredById",
                table: "GroupInactiveEncourageLogs",
                column: "TriggeredById");

            migrationBuilder.CreateIndex(
                name: "IX_GroupReports_GroupId_ReporterUserId_ResolvedAt",
                table: "GroupReports",
                columns: new[] { "GroupId", "ReporterUserId", "ResolvedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupReports_ReporterUserId_CairoDate",
                table: "GroupReports",
                columns: new[] { "ReporterUserId", "CairoDate" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupReports_ResolvedById",
                table: "GroupReports",
                column: "ResolvedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EncouragementLogs");

            migrationBuilder.DropTable(
                name: "GroupInactiveEncourageLogs");

            migrationBuilder.DropTable(
                name: "GroupReports");

            migrationBuilder.DropTable(
                name: "EncouragementTemplates");

            migrationBuilder.DropColumn(
                name: "IsSystemMessage",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "AllowEncouragement",
                table: "AspNetUsers");
        }
    }
}
