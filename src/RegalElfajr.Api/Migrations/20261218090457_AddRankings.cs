using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegalElfajr.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRankings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSettings", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "RankingMonths",
                columns: table => new
                {
                    HijriYear = table.Column<int>(type: "int", nullable: false),
                    HijriMonth = table.Column<int>(type: "int", nullable: false),
                    FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    HijriOffset = table.Column<int>(type: "int", nullable: false),
                    FinalizedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RankedUsers = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RankingMonths", x => new { x.HijriYear, x.HijriMonth });
                });

            migrationBuilder.CreateTable(
                name: "MonthlyRankings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HijriYear = table.Column<int>(type: "int", nullable: false),
                    HijriMonth = table.Column<int>(type: "int", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rank = table.Column<int>(type: "int", nullable: false),
                    FajrMosqueDays = table.Column<int>(type: "int", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false),
                    LongestStreak = table.Column<int>(type: "int", nullable: false),
                    CongratsSentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CongratsMessageId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyRankings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MonthlyRankings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MonthlyRankings_Groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MonthlyRankings_RankingMonths_HijriYear_HijriMonth",
                        columns: x => new { x.HijriYear, x.HijriMonth },
                        principalTable: "RankingMonths",
                        principalColumns: new[] { "HijriYear", "HijriMonth" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DailyLogs_Date",
                table: "DailyLogs",
                column: "Date")
                .Annotation("SqlServer:Include", new[] { "UserId", "HabitKey", "Value" });

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyRankings_GroupId",
                table: "MonthlyRankings",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyRankings_HijriYear_HijriMonth_GroupId_Rank",
                table: "MonthlyRankings",
                columns: new[] { "HijriYear", "HijriMonth", "GroupId", "Rank" });

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyRankings_HijriYear_HijriMonth_GroupId_UserId",
                table: "MonthlyRankings",
                columns: new[] { "HijriYear", "HijriMonth", "GroupId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyRankings_UserId",
                table: "MonthlyRankings",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppSettings");

            migrationBuilder.DropTable(
                name: "MonthlyRankings");

            migrationBuilder.DropTable(
                name: "RankingMonths");

            migrationBuilder.DropIndex(
                name: "IX_DailyLogs_Date",
                table: "DailyLogs");
        }
    }
}
