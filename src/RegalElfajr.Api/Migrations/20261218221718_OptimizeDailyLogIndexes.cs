using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegalElfajr.Api.Migrations
{
    /// <inheritdoc />
    public partial class OptimizeDailyLogIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DailyLogs_Date",
                table: "DailyLogs");

            migrationBuilder.CreateIndex(
                name: "IX_DailyLogs_Date_FajrMosque",
                table: "DailyLogs",
                column: "Date",
                filter: "[HabitKey] = 'fajr' AND [Value] = 2")
                .Annotation("SqlServer:Include", new[] { "UserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DailyLogs_Date_FajrMosque",
                table: "DailyLogs");

            migrationBuilder.CreateIndex(
                name: "IX_DailyLogs_Date",
                table: "DailyLogs",
                column: "Date")
                .Annotation("SqlServer:Include", new[] { "UserId", "HabitKey", "Value" });
        }
    }
}
