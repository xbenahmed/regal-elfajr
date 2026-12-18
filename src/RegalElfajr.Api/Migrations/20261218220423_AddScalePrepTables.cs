using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegalElfajr.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddScalePrepTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MonthlyUserStats",
                columns: table => new
                {
                    HijriYear = table.Column<int>(type: "int", nullable: false),
                    HijriMonth = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FajrMosqueDays = table.Column<int>(type: "int", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false),
                    LongestStreak = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyUserStats", x => new { x.HijriYear, x.HijriMonth, x.UserId });
                    table.ForeignKey(
                        name: "FK_MonthlyUserStats_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PushSendLogs",
                columns: table => new
                {
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrayerKey = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    CairoDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PushSendLogs", x => new { x.SubscriptionId, x.PrayerKey, x.CairoDate });
                    table.ForeignKey(
                        name: "FK_PushSendLogs_PushSubscriptions_SubscriptionId",
                        column: x => x.SubscriptionId,
                        principalTable: "PushSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyUserStats_HijriYear_HijriMonth_FajrMosqueDays_Points_LongestStreak",
                table: "MonthlyUserStats",
                columns: new[] { "HijriYear", "HijriMonth", "FajrMosqueDays", "Points", "LongestStreak" });

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyUserStats_UserId",
                table: "MonthlyUserStats",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PushSendLogs_CairoDate",
                table: "PushSendLogs",
                column: "CairoDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MonthlyUserStats");

            migrationBuilder.DropTable(
                name: "PushSendLogs");
        }
    }
}
