using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegalElfajr.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPushSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PushSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Endpoint = table.Column<string>(type: "varchar(2048)", unicode: false, maxLength: 2048, nullable: false),
                    EndpointHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    P256dh = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    Auth = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Governorate = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    TimeZone = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Digits = table.Column<string>(type: "varchar(4)", unicode: false, maxLength: 4, nullable: false),
                    FajrMinutes = table.Column<short>(type: "smallint", nullable: true),
                    DhuhrMinutes = table.Column<short>(type: "smallint", nullable: true),
                    AsrMinutes = table.Column<short>(type: "smallint", nullable: true),
                    MaghribMinutes = table.Column<short>(type: "smallint", nullable: true),
                    IshaMinutes = table.Column<short>(type: "smallint", nullable: true),
                    FajrLogReminder = table.Column<bool>(type: "bit", nullable: false),
                    FajrLoggedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    LastReminderAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FailureCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PushSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PushSubscriptions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_EndpointHash",
                table: "PushSubscriptions",
                column: "EndpointHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_UserId",
                table: "PushSubscriptions",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PushSubscriptions");
        }
    }
}
